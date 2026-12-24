using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using BioBuzzSim.Audio;
using BioBuzzSim.Field;
using BioBuzzSim.Game;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Network
{
    /// <summary>
    /// Zero-dependency Host-Authoritative 50 Hz (FixedUpdate-locked) LAN UDP multiplayer manager for 1v1 Red vs Blue PK:
    /// - Host (Red Alliance) simulates all PhysX physics (both VESPA robots, 56 balls, both Hives, G407 fouls & DQ)
    ///   and emits delta-compressed world snapshots (~150–250 B avg, zero multicast storms during matches).
    /// - Client (Blue Alliance) sends 50 Hz + immediate-edge PS5/keyboard inputs (~25 B), drops out-of-order packets,
    ///   and smoothly interpolates + dead-reckons robots, Hives, and active balls at full monitor FPS (60–144+ Hz).
    /// - Built-in Minecraft-style UDP LAN room discovery (port 47778) plus direct IP fallback (port 47777).
    /// </summary>
    public class BioBuzzLanManager : MonoBehaviour
    {
        public const int DefaultGamePort = 47777;
        public const int DiscoveryPort = 47778;
        private const string MulticastGroupIpAddress = "224.0.2.69";
        private const uint PacketMagic = 0x42425A33; // "BBZ3"
        private const byte ProtocolVersion = 2;

        private const byte PktHello = 1;
        private const byte PktWelcome = 2;
        private const byte PktClientInput = 3;
        private const byte PktWorldSnapshot = 4;
        private const byte PktDisconnect = 5;
        private const byte PktDiscoveryBeacon = 6;
        private const byte PktDiscoveryQuery = 7;

        private const byte EvtScopeArena = 0;
        private const byte EvtScopeMech = 1;

        private const float SendIntervalSec = 1f / 50f;
        private const float BeaconIntervalSec = 1.00f;
        private const float ActiveQueryIntervalSec = 1.50f;
        private const float PeerTimeoutSec = 5.0f;
        private const float RoomExpireSec = 3.5f;
        private const int EventRingCapacity = 4;
        private const int MaxTrackedBalls = 64;
        private const int RotatingBallRefreshPerTick = 8;
        private const int SIO_UDP_CONNRESET = -1744830452;

        private const string LastIpPrefsKey = "BioBuzzSim_LanLastIp";

        public enum LanState
        {
            Idle = 0,
            HostingWaiting = 1,
            HostingConnected = 2,
            HostingInMatch = 3,
            Connecting = 4,
            ClientLobby = 5,
            ClientInMatch = 6
        }

        public struct DiscoveredRoom
        {
            public string HostIp;
            public int GamePort;
            public string HostName;
            public bool TimedPk;
            public bool InMatch;
            public int PlayerCount;
            public int PingMs;
            public float LastSeenTime;
        }

        private struct NetEventEntry
        {
            public uint Seq;
            public byte Scope;
            public byte Type;
            public byte Arg1;
            public byte Arg2;
        }

        [SerializeField] private BioBuzzMatchManager matchManager;

        private UdpClient gameSocket;
        private UdpClient discoverySocket;
        private UdpClient querySocket;
        private IPAddress multicastGroupIp;
        private IPEndPoint remotePeer;
        private int activeGamePort = DefaultGamePort;

        private readonly List<Rigidbody> orderedBalls = new List<Rigidbody>(64);
        private readonly List<DiscoveredRoom> discoveredRooms = new List<DiscoveredRoom>(8);
        private readonly NetEventEntry[] hostEventRing = new NetEventEntry[EventRingCapacity];
        private uint nextHostEventSeq = 1;
        private uint lastClientEventSeq;

        private readonly MemoryStream writeStream = new MemoryStream(1400);
        private BinaryWriter writer;
        private readonly byte[] recvBuffer = new byte[2048];
        private MemoryStream readStream;
        private BinaryReader reader;
        private EndPoint scratchRemoteEp = new IPEndPoint(IPAddress.Any, 0);
        private readonly List<NetEventEntry> scratchPendingEvents = new List<NetEventEntry>(16);

        // Host delta-compressed ball tracking (cuts average Wi-Fi packet size by ~70%)
        private readonly short[] lastBallQx = new short[MaxTrackedBalls];
        private readonly short[] lastBallQy = new short[MaxTrackedBalls];
        private readonly short[] lastBallQz = new short[MaxTrackedBalls];
        private readonly byte[] lastBallRx = new byte[MaxTrackedBalls];
        private readonly byte[] lastBallRy = new byte[MaxTrackedBalls];
        private readonly byte[] lastBallRz = new byte[MaxTrackedBalls];
        private readonly byte[] dirtyBallIndices = new byte[MaxTrackedBalls];
        private readonly bool[] ballIncludedScratch = new bool[MaxTrackedBalls];
        private int ballRefreshCursor;
        private bool hostForceFullBalls = true;

        // Client per-frame 60-144 FPS smooth ball interpolation buffers
        private readonly Vector3[] clientBallTargetPos = new Vector3[MaxTrackedBalls];
        private readonly Quaternion[] clientBallTargetRot = new Quaternion[MaxTrackedBalls];
        private readonly bool[] clientBallNeedsInterp = new bool[MaxTrackedBalls];
        private uint lastReceivedHostTick;
        private uint lastReceivedClientInputSeq;
        private byte lastSentInputEdgeHash;
        private byte lastSentInputFlagHash;

        private RobotRemoteInputState localClientInput;
        private uint clientInputSeq;
        private uint hostTick;
        private uint lastEchoClientTimeMs;
        private float nextSendTime;
        private float lastHostSnapSentTime;
        private float nextHelloTime;
        private float nextBeaconTime;
        private float nextQueryTime;
        private float lastPeerPacketTime;
        private float smoothedRttMs;
        private bool clientNeedsFirstSnap;
        private bool savedRunInBackground;
        private bool eventsSubscribed;
        private bool isBrowsingRooms;
        private readonly List<IPAddress> cachedLocalIps = new List<IPAddress>(8);
        private readonly List<IPAddress> cachedBroadcastIps = new List<IPAddress>(8);

        public LanState CurrentState { get; private set; } = LanState.Idle;
        public bool IsHosting => CurrentState == LanState.HostingWaiting || CurrentState == LanState.HostingConnected || CurrentState == LanState.HostingInMatch;
        public bool IsClient => CurrentState == LanState.Connecting || CurrentState == LanState.ClientLobby || CurrentState == LanState.ClientInMatch;
        public bool IsConnected => CurrentState == LanState.HostingConnected || CurrentState == LanState.HostingInMatch || CurrentState == LanState.ClientLobby || CurrentState == LanState.ClientInMatch;
        public bool IsInLanMatch => CurrentState == LanState.HostingInMatch || CurrentState == LanState.ClientInMatch;
        public bool IsBrowsingRooms => isBrowsingRooms && !IsHosting && !IsClient;
        public int ActiveGamePort => activeGamePort;
        public bool HostTimedPk { get; private set; } = true;
        public int PingMs => Mathf.RoundToInt(smoothedRttMs);
        private string statusKey = "lan_st_idle";
        private object[] statusArgs = Array.Empty<object>();
        public string StatusMessage => BioBuzzLocalization.F(statusKey, statusArgs);

        private void SetStatus(string key, params object[] args)
        {
            statusKey = key;
            statusArgs = args ?? Array.Empty<object>();
        }
        public string LocalIpDisplay { get; private set; } = "127.0.0.1";
        public string ConnectedPeerLabel { get; private set; } = string.Empty;
        public string LastTargetIp => PlayerPrefs.GetString(LastIpPrefsKey, "127.0.0.1");
        public IReadOnlyList<DiscoveredRoom> DiscoveredRooms => discoveredRooms;

        public event Action OnLanStateChanged;

        private void Awake()
        {
            writer = new BinaryWriter(writeStream, Encoding.UTF8, leaveOpen: true);
            readStream = new MemoryStream(recvBuffer, 0, recvBuffer.Length, writable: false, publiclyVisible: true);
            reader = new BinaryReader(readStream, Encoding.UTF8, leaveOpen: true);
            multicastGroupIp = IPAddress.Parse(MulticastGroupIpAddress);
            if (!matchManager) matchManager = FindAnyObjectByType<BioBuzzMatchManager>();
            LocalIpDisplay = DetectLocalLanIpDisplay();
        }

        private void Start()
        {
            CacheOrderedBalls();
            SubscribeHostEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeHostEvents();
            CloseAllSockets();
        }

        private void OnApplicationQuit()
        {
            SendDisconnectPacketIfPeer();
            CloseAllSockets();
        }

        private void FixedUpdate()
        {
            // Lock Host authoritative snapshot emission directly to 50 Hz PhysX FixedUpdate
            // (eliminates 60Hz-vs-50Hz beat-frequency stutter and duplicate physics frames!)
            if (IsHosting && remotePeer != null)
            {
                PollHostGameSocket();
                SendWorldSnapshotToClient();
                lastHostSnapSentTime = Time.unscaledTime;
            }
        }

        private void Update()
        {
            if (IsBrowsingRooms || CurrentState == LanState.HostingWaiting)
            {
                PollDiscoverySocket();
            }

            if (IsBrowsingRooms && Time.unscaledTime >= nextQueryTime)
            {
                nextQueryTime = Time.unscaledTime + ActiveQueryIntervalSec;
                SendDiscoveryQuery();
            }

            if (IsHosting)
            {
                PollHostGameSocket();
                TickHost();
            }
            else if (IsClient)
            {
                PollClientGameSocket();
                TickClient();
                SmoothClientBalls();
            }
        }

        public void SetHostMode(bool timedPk)
        {
            HostTimedPk = timedPk;
            if (IsHosting && matchManager != null && CurrentState != LanState.HostingInMatch)
            {
                matchManager.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk);
            }
            OnLanStateChanged?.Invoke();
        }

        public void StartRoomBrowser()
        {
            isBrowsingRooms = true;
            RefreshNetworkInterfaceTargets();
            EnsureDiscoverySocketOpen();
            nextQueryTime = 0f; // Trigger immediate active LAN scan query
            SendDiscoveryQuery();
            OnLanStateChanged?.Invoke();
        }

        public void RefreshRoomSearchNow()
        {
            discoveredRooms.Clear();
            RefreshNetworkInterfaceTargets();
            LocalIpDisplay = DetectLocalLanIpDisplay();
            if (!IsHosting && !IsClient)
            {
                isBrowsingRooms = true;
                EnsureDiscoverySocketOpen();
                SendDiscoveryQuery();
                nextQueryTime = Time.unscaledTime + ActiveQueryIntervalSec;
            }
            OnLanStateChanged?.Invoke();
        }

        public void StopRoomBrowser()
        {
            isBrowsingRooms = false;
            CloseSocket(ref querySocket);
            if (!IsHosting)
            {
                CloseSocket(ref discoverySocket);
            }
            discoveredRooms.Clear();
        }

        private void EnsureQuerySocketOpen()
        {
            if (querySocket != null) return;
            try
            {
                querySocket = new UdpClient(0); // Ephemeral port guarantees direct unicast replies on Windows even on same PC!
                DisableWindowsConnReset(querySocket);
                querySocket.EnableBroadcast = true;
            }
            catch
            {
                CloseSocket(ref querySocket);
            }
        }

        private void EnsureDiscoverySocketOpen()
        {
            if (discoverySocket != null) return;
            try
            {
                discoverySocket = new UdpClient();
                discoverySocket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                DisableWindowsConnReset(discoverySocket);
                discoverySocket.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                discoverySocket.EnableBroadcast = true;
                discoverySocket.MulticastLoopback = true;

                // Join Minecraft-style IPv4 multicast group on EVERY active IPv4 interface so multi-NIC
                // Windows PCs (Wi-Fi + VPN/Hotspot) never miss room beacons or search queries!
                for (int i = 0; i < cachedLocalIps.Count; i++)
                {
                    try { discoverySocket.JoinMulticastGroup(multicastGroupIp, cachedLocalIps[i]); }
                    catch { }
                }
                try { discoverySocket.JoinMulticastGroup(multicastGroupIp); }
                catch { }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BioBuzzLan] Discovery socket unavailable (direct IP still works): {ex.Message}");
                CloseSocket(ref discoverySocket);
            }
        }

        public bool StartHost(bool timedPk, int port = DefaultGamePort)
        {
            Disconnect(returnToMainMenu: false);
            CacheOrderedBalls();
            SubscribeHostEvents();

            HostTimedPk = timedPk;
            activeGamePort = port;
            RefreshNetworkInterfaceTargets();
            LocalIpDisplay = DetectLocalLanIpDisplay();

            try
            {
                gameSocket = new UdpClient(port);
                ConfigureGameSocket(gameSocket);
                gameSocket.EnableBroadcast = true;
            }
            catch (Exception ex)
            {
                SetStatus("lan_st_host_fail", port, ex.Message);
                OnLanStateChanged?.Invoke();
                return false;
            }

            // Open shared DiscoverySocket so Host instantly replies unicast to Client active Search queries!
            EnsureDiscoverySocketOpen();

            savedRunInBackground = Application.runInBackground;
            Application.runInBackground = true;

            remotePeer = null;
            hostTick = 0;
            lastReceivedClientInputSeq = 0;
            lastEchoClientTimeMs = 0;
            smoothedRttMs = 0f;
            hostForceFullBalls = true;
            ballRefreshCursor = 0;
            Array.Clear(hostEventRing, 0, hostEventRing.Length);
            nextHostEventSeq = 1;

            matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk);

            CurrentState = LanState.HostingWaiting;
            SetStatus("lan_st_hosting", LocalIpDisplay, port);
            ConnectedPeerLabel = string.Empty;
            nextBeaconTime = 0f;
            OnLanStateChanged?.Invoke();
            return true;
        }

        public bool StartClient(string hostIp, int port = DefaultGamePort)
        {
            Disconnect(returnToMainMenu: false);
            CacheOrderedBalls();

            string trimmed = string.IsNullOrWhiteSpace(hostIp) ? "127.0.0.1" : hostIp.Trim();
            if (!IPAddress.TryParse(trimmed, out IPAddress parsedIp))
            {
                try
                {
                    IPAddress[] addrs = Dns.GetHostAddresses(trimmed);
                    foreach (var a in addrs)
                    {
                        if (a.AddressFamily == AddressFamily.InterNetwork)
                        {
                            parsedIp = a;
                            break;
                        }
                    }
                }
                catch
                {
                    parsedIp = null;
                }
            }

            if (parsedIp == null)
            {
                SetStatus("lan_st_bad_ip", trimmed);
                OnLanStateChanged?.Invoke();
                return false;
            }

            PlayerPrefs.SetString(LastIpPrefsKey, trimmed);
            PlayerPrefs.Save();

            try
            {
                gameSocket = new UdpClient(0); // Ephemeral local port allows two instances on 127.0.0.1
                ConfigureGameSocket(gameSocket);
            }
            catch (Exception ex)
            {
                SetStatus("lan_st_client_fail", ex.Message);
                OnLanStateChanged?.Invoke();
                return false;
            }

            savedRunInBackground = Application.runInBackground;
            Application.runInBackground = true;

            remotePeer = new IPEndPoint(parsedIp, port);
            activeGamePort = port;
            localClientInput = default;
            clientInputSeq = 0;
            lastClientEventSeq = 0;
            lastReceivedHostTick = 0;
            lastSentInputEdgeHash = 0;
            lastSentInputFlagHash = 0;
            clientNeedsFirstSnap = true;
            Array.Clear(clientBallNeedsInterp, 0, clientBallNeedsInterp.Length);
            smoothedRttMs = 0f;
            lastPeerPacketTime = Time.unscaledTime;
            nextHelloTime = 0f;

            matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.ClientBlue, HostTimedPk);

            CurrentState = LanState.Connecting;
            SetStatus("lan_st_connecting", parsedIp, port);
            ConnectedPeerLabel = $"{parsedIp}:{port}";
            OnLanStateChanged?.Invoke();
            return true;
        }

        public void HostStartMatch()
        {
            if (CurrentState != LanState.HostingConnected && CurrentState != LanState.HostingInMatch)
            {
                return;
            }

            CurrentState = LanState.HostingInMatch;
            SetStatus(HostTimedPk ? "lan_st_pk_live" : "lan_st_free_live");
            matchManager?.StartLanMatchAsHost(HostTimedPk);
            hostForceFullBalls = true;
            SendWorldSnapshotToClient();
            lastHostSnapSentTime = Time.unscaledTime;
            OnLanStateChanged?.Invoke();
        }

        public void HostReturnToLobby()
        {
            if (!IsHosting) return;
            if (matchManager != null)
            {
                matchManager.ShowMainMenu(snapCamera: false);
                matchManager.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk);
            }
            CurrentState = remotePeer != null ? LanState.HostingConnected : LanState.HostingWaiting;
            if (remotePeer != null) SetStatus("lan_st_blue_ready", ConnectedPeerLabel);
            else SetStatus("lan_st_hosting", LocalIpDisplay, activeGamePort);
            hostForceFullBalls = true;
            if (remotePeer != null) SendWorldSnapshotToClient();
            OnLanStateChanged?.Invoke();
        }

        public void Disconnect(bool returnToMainMenu = false)
        {
            bool wasActive = CurrentState != LanState.Idle;
            SendDisconnectPacketIfPeer();
            CloseSocket(ref gameSocket);
            if (!isBrowsingRooms)
            {
                CloseSocket(ref discoverySocket);
            }
            remotePeer = null;
            ConnectedPeerLabel = string.Empty;
            smoothedRttMs = 0f;

            if (wasActive)
            {
                Application.runInBackground = savedRunInBackground;
            }

            CurrentState = LanState.Idle;
            SetStatus("lan_st_idle");

            if (matchManager != null)
            {
                if (returnToMainMenu)
                {
                    matchManager.ShowMainMenu(snapCamera: false);
                }
                else if (matchManager.NetworkRole != BioBuzzMatchManager.LanSessionRole.Solo)
                {
                    matchManager.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.Solo, false);
                }
            }

            OnLanStateChanged?.Invoke();
        }

        // =========================================================================
        // HOST LOOP (RED ALLIANCE · AUTHORITATIVE SIMULATION)
        // =========================================================================

        private void TickHost()
        {
            float now = Time.unscaledTime;

            // ONLY broadcast periodic LAN multicast/subnet discovery beacons while waiting for Blue to join!
            // Never blast Wi-Fi multicast/broadcast during an active match (prevents 100-300 ms Wi-Fi DTIM spikes).
            if (CurrentState == LanState.HostingWaiting && now >= nextBeaconTime)
            {
                nextBeaconTime = now + BeaconIntervalSec;
                SendDiscoveryBeacon(unicastReplyTarget: null, echoQueryMs: 0);
            }

            // Timeout check if Client stopped responding
            if (remotePeer != null && (now - lastPeerPacketTime) > PeerTimeoutSec)
            {
                remotePeer = null;
                ConnectedPeerLabel = string.Empty;
                lastReceivedClientInputSeq = 0;
                if (matchManager?.BlueRobotDrive != null)
                {
                    matchManager.BlueRobotDrive.ResetRemoteEdgeState();
                }
                if (matchManager?.BlueRobotShooter != null)
                {
                    matchManager.BlueRobotShooter.ResetRemoteEdgeState();
                }

                if (CurrentState == LanState.HostingInMatch)
                {
                    matchManager?.ShowMainMenu(snapCamera: false);
                    matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk);
                }
                CurrentState = LanState.HostingWaiting;
                SetStatus("lan_st_blue_lost", LocalIpDisplay, activeGamePort);
                OnLanStateChanged?.Invoke();
                return;
            }

            // Safety fallback if FixedUpdate didn't fire recently (e.g., transient frame hitch)
            if (remotePeer != null && (now - lastHostSnapSentTime) >= 0.05f)
            {
                SendWorldSnapshotToClient();
                lastHostSnapSentTime = now;
            }
        }

        private void PollHostGameSocket()
        {
            if (gameSocket == null) return;
            Socket sock = gameSocket.Client;
            int guard = 0;
            while (sock != null && sock.Available > 0 && guard++ < 64)
            {
                try
                {
                    int len = sock.ReceiveFrom(recvBuffer, 0, recvBuffer.Length, SocketFlags.None, ref scratchRemoteEp);
                    if (len >= 5 && scratchRemoteEp is IPEndPoint sender)
                    {
                        HandleHostPacket(len, sender);
                    }
                }
                catch (SocketException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }

        private void HandleHostPacket(int dataLen, IPEndPoint sender)
        {
            readStream.Position = 0;
            if (reader.ReadUInt32() != PacketMagic) return;
            byte pktType = reader.ReadByte();

            if (pktType == PktHello)
            {
                if (dataLen < 6) return;
                byte ver = reader.ReadByte();
                if (ver != ProtocolVersion) return;

                bool isNewOrSamePeer = remotePeer == null || remotePeer.Equals(sender);
                if (!isNewOrSamePeer) return;

                remotePeer = new IPEndPoint(sender.Address, sender.Port);
                lastPeerPacketTime = Time.unscaledTime;
                ConnectedPeerLabel = $"{sender.Address}:{sender.Port}";
                lastReceivedClientInputSeq = 0;
                hostForceFullBalls = true;

                SendWelcome(remotePeer);

                if (CurrentState == LanState.HostingWaiting)
                {
                    CurrentState = LanState.HostingConnected;
                    SetStatus("lan_st_blue_joined", ConnectedPeerLabel);
                    matchManager?.PlayUiConfirm();
                    OnLanStateChanged?.Invoke();
                }
                SendWorldSnapshotToClient();
                lastHostSnapSentTime = Time.unscaledTime;
            }
            else if (pktType == PktClientInput && remotePeer != null && remotePeer.Equals(sender))
            {
                if (dataLen < 26) return;
                lastPeerPacketTime = Time.unscaledTime;
                uint seq = reader.ReadUInt32();
                if (seq <= lastReceivedClientInputSeq) return; // Ignore out-of-order stale input packets
                lastReceivedClientInputSeq = seq;

                uint clientTimeMs = reader.ReadUInt32();
                lastEchoClientTimeMs = clientTimeMs;

                var inp = new RobotRemoteInputState
                {
                    Move = new Vector2(reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f),
                    Turn = reader.ReadInt16() / 32767f,
                    ManualTurretDir = reader.ReadSByte() / 127f
                };
                byte flags = reader.ReadByte();
                inp.SlowHeld = (flags & (1 << 0)) != 0;
                inp.IntakeHeld = (flags & (1 << 1)) != 0;
                inp.FireHeld = (flags & (1 << 2)) != 0;
                inp.OuttakeHeld = (flags & (1 << 3)) != 0;
                inp.ScoopDownHeld = (flags & (1 << 4)) != 0;
                inp.ScoopUpHeld = (flags & (1 << 5)) != 0;
                inp.HasSeparateScoopUp = (flags & (1 << 6)) != 0;

                inp.ToggleDriveSeq = reader.ReadByte();
                inp.ToggleAutoAimSeq = reader.ReadByte();
                inp.ResetDefaultHeadingSeq = reader.ReadByte();
                inp.ZeroHeadingSeq = reader.ReadByte();
                inp.ScoopToggleSeq = reader.ReadByte();
                inp.OuttakeTapSeq = reader.ReadByte();

                matchManager?.BlueRobotDrive?.SetRemoteInput(in inp);
                matchManager?.BlueRobotShooter?.SetRemoteInput(in inp);
            }
            else if (pktType == PktDisconnect && remotePeer != null && remotePeer.Equals(sender))
            {
                remotePeer = null;
                ConnectedPeerLabel = string.Empty;
                lastReceivedClientInputSeq = 0;
                if (CurrentState == LanState.HostingInMatch)
                {
                    matchManager?.ShowMainMenu(snapCamera: false);
                    matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk);
                }
                CurrentState = LanState.HostingWaiting;
                SetStatus("lan_st_blue_left", LocalIpDisplay, activeGamePort);
                OnLanStateChanged?.Invoke();
            }
        }

        private void SendWelcome(IPEndPoint target)
        {
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktWelcome);
            writer.Write(ProtocolVersion);
            writer.Write(HostTimedPk);
            writer.Write((byte)Mathf.Min(orderedBalls.Count, 255));
            writer.Write(Environment.MachineName ?? "BioBuzzHost");
            SendBufferTo(target);
        }

        private void SendDiscoveryBeacon(IPEndPoint unicastReplyTarget = null, uint echoQueryMs = 0)
        {
            UdpClient senderSock = gameSocket ?? discoverySocket;
            if (senderSock == null) return;

            bool inMatchOrFull = remotePeer != null || CurrentState == LanState.HostingInMatch;
            byte playerCount = (byte)(remotePeer != null ? 2 : 1);

            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktDiscoveryBeacon);
            writer.Write(ProtocolVersion);
            writer.Write((ushort)activeGamePort);
            writer.Write(HostTimedPk);
            writer.Write(inMatchOrFull);
            writer.Write(playerCount);
            writer.Write(echoQueryMs);
            writer.Write(Environment.MachineName ?? "BioBuzzHost");
            byte[] payload = writeStream.ToArray();

            if (unicastReplyTarget != null)
            {
                try { senderSock.Send(payload, payload.Length, unicastReplyTarget); }
                catch (SocketException) { }
                return;
            }

            // 1. Minecraft-style IPv4 Multicast (works across routers that filter 255.255.255.255)
            try { senderSock.Send(payload, payload.Length, new IPEndPoint(multicastGroupIp, DiscoveryPort)); }
            catch (SocketException) { }

            // 2. Per-NIC directed subnet broadcasts (fixes Windows multi-NIC VPN/Wi-Fi broadcast routing!)
            for (int i = 0; i < cachedBroadcastIps.Count; i++)
            {
                try { senderSock.Send(payload, payload.Length, new IPEndPoint(cachedBroadcastIps[i], DiscoveryPort)); }
                catch (SocketException) { }
            }

            // 3. Global LAN broadcast + local loopback (for same-PC dual-window testing)
            try { senderSock.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); }
            catch (SocketException) { }
            try { senderSock.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, DiscoveryPort)); }
            catch (SocketException) { }
        }

        private void SendDiscoveryQuery()
        {
            EnsureQuerySocketOpen();
            UdpClient senderSock = querySocket ?? discoverySocket;
            if (senderSock == null) return;
            uint nowMs = (uint)(Time.unscaledTimeAsDouble * 1000.0);

            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktDiscoveryQuery);
            writer.Write(ProtocolVersion);
            writer.Write(nowMs);
            byte[] payload = writeStream.ToArray();

            try { senderSock.Send(payload, payload.Length, new IPEndPoint(multicastGroupIp, DiscoveryPort)); }
            catch (SocketException) { }
            for (int i = 0; i < cachedBroadcastIps.Count; i++)
            {
                try { senderSock.Send(payload, payload.Length, new IPEndPoint(cachedBroadcastIps[i], DiscoveryPort)); }
                catch (SocketException) { }
            }
            try { senderSock.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); }
            catch (SocketException) { }
            try { senderSock.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, DiscoveryPort)); }
            catch (SocketException) { }
        }

        private void SendWorldSnapshotToClient()
        {
            if (gameSocket == null || remotePeer == null || matchManager == null) return;
            hostTick++;

            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktWorldSnapshot);
            writer.Write(hostTick);
            writer.Write(lastEchoClientTimeMs);

            // Match State
            writer.Write((byte)matchManager.CurrentMode);
            writer.Write((byte)matchManager.CurrentPhase);
            float clockSec = matchManager.IsTimedMode ? matchManager.RemainingSeconds : matchManager.ElapsedSeconds;
            writer.Write(clockSec);
            writer.Write(matchManager.CountdownRemaining);
            writer.Write((byte)matchManager.Outcome);

            // Red Alliance Telemetry
            writer.Write((byte)Mathf.Clamp(matchManager.HiveTipCount, 0, 255));
            writer.Write((ushort)Mathf.Clamp(matchManager.RedPenaltyBonusPoints, 0, 65535));
            writer.Write((byte)Mathf.Clamp(matchManager.RaisedCellBallCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.RedGardenBallCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.MajorFoulCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.YellowCardCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(matchManager.NextFoulRemainingSeconds * 10f), 0, 255));
            writer.Write(PackRobotFlags(matchManager.IsRobotParked, matchManager.IsOverloaded, matchManager.RobotDrive, matchManager.RobotShooter));
            writer.Write((byte)Mathf.Clamp(matchManager.RobotShooter != null ? matchManager.RobotShooter.HeldPollenCount : 0, 0, 255));

            // Blue Alliance Telemetry
            writer.Write((byte)Mathf.Clamp(matchManager.BlueHiveTipCount, 0, 255));
            writer.Write((ushort)Mathf.Clamp(matchManager.OpponentPenaltyPoints, 0, 65535));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueRaisedCellBallCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueGardenBallCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueMajorFoulCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueYellowCardCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(matchManager.BlueNextFoulRemainingSeconds * 10f), 0, 255));
            writer.Write(PackRobotFlags(matchManager.IsBlueRobotParked, matchManager.IsBlueOverloaded, matchManager.BlueRobotDrive, matchManager.BlueRobotShooter));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueRobotShooter != null ? matchManager.BlueRobotShooter.HeldPollenCount : 0, 0, 255));

            // Red & Blue Robot Poses + Mechanisms
            WriteRobotTransform(matchManager.RobotDrive, matchManager.RobotShooter);
            WriteRobotTransform(matchManager.BlueRobotDrive, matchManager.BlueRobotShooter);

            // Both Hives
            writer.Write(matchManager.RedHive != null ? matchManager.RedHive.CurrentTiltDegrees : 34f);
            writer.Write(matchManager.BlueHive != null ? matchManager.BlueHive.CurrentTiltDegrees : 34f);

            // Reliable 4-entry Event Ring
            writer.Write((byte)EventRingCapacity);
            for (int i = 0; i < EventRingCapacity; i++)
            {
                NetEventEntry e = hostEventRing[i];
                writer.Write(e.Seq);
                writer.Write(e.Scope);
                writer.Write(e.Type);
                writer.Write(e.Arg1);
                writer.Write(e.Arg2);
            }

            // Delta-compressed + rotating self-healing Ball Sync (~70% smaller UDP payloads over Wi-Fi!)
            int ballCount = Mathf.Min(orderedBalls.Count, MaxTrackedBalls);
            int dirtyCount = 0;
            bool forceAll = hostForceFullBalls;
            hostForceFullBalls = false;

            if (forceAll)
            {
                for (int i = 0; i < ballCount; i++)
                {
                    dirtyBallIndices[dirtyCount++] = (byte)i;
                }
            }
            else
            {
                Array.Clear(ballIncludedScratch, 0, ballCount);
                for (int i = 0; i < ballCount; i++)
                {
                    Rigidbody rb = orderedBalls[i];
                    if (rb == null) continue;
                    Vector3 p = rb.transform.position;
                    Vector3 e = rb.transform.eulerAngles;
                    short qx = QuantizePos(p.x);
                    short qy = QuantizePos(p.y);
                    short qz = QuantizePos(p.z);
                    byte rx = QuantizeAngleByte(e.x);
                    byte ry = QuantizeAngleByte(e.y);
                    byte rz = QuantizeAngleByte(e.z);

                    bool moved = Mathf.Abs(qx - lastBallQx[i]) >= 3 ||
                                 Mathf.Abs(qy - lastBallQy[i]) >= 3 ||
                                 Mathf.Abs(qz - lastBallQz[i]) >= 3 ||
                                 Mathf.Abs(rx - lastBallRx[i]) >= 2 ||
                                 Mathf.Abs(ry - lastBallRy[i]) >= 2 ||
                                 Mathf.Abs(rz - lastBallRz[i]) >= 2;
                    if (moved)
                    {
                        ballIncludedScratch[i] = true;
                        dirtyBallIndices[dirtyCount++] = (byte)i;
                    }
                }

                // Rotating 8-ball baseline refresh guarantees packet-loss self-healing within ~140 ms
                if (ballCount > 0)
                {
                    int refresh = Mathf.Min(RotatingBallRefreshPerTick, ballCount);
                    for (int k = 0; k < refresh; k++)
                    {
                        int idx = (ballRefreshCursor + k) % ballCount;
                        if (!ballIncludedScratch[idx])
                        {
                            ballIncludedScratch[idx] = true;
                            dirtyBallIndices[dirtyCount++] = (byte)idx;
                        }
                    }
                    ballRefreshCursor = (ballRefreshCursor + refresh) % ballCount;
                }
            }

            writer.Write((byte)dirtyCount);
            for (int k = 0; k < dirtyCount; k++)
            {
                int i = dirtyBallIndices[k];
                Rigidbody rb = orderedBalls[i];
                Vector3 p = rb != null ? rb.transform.position : Vector3.zero;
                Vector3 e = rb != null ? rb.transform.eulerAngles : Vector3.zero;
                short qx = QuantizePos(p.x);
                short qy = QuantizePos(p.y);
                short qz = QuantizePos(p.z);
                byte rx = QuantizeAngleByte(e.x);
                byte ry = QuantizeAngleByte(e.y);
                byte rz = QuantizeAngleByte(e.z);

                lastBallQx[i] = qx;
                lastBallQy[i] = qy;
                lastBallQz[i] = qz;
                lastBallRx[i] = rx;
                lastBallRy[i] = ry;
                lastBallRz[i] = rz;

                writer.Write((byte)i);
                writer.Write(qx);
                writer.Write(qy);
                writer.Write(qz);
                writer.Write(rx);
                writer.Write(ry);
                writer.Write(rz);
            }

            SendBufferTo(remotePeer);
        }

        // =========================================================================
        // CLIENT LOOP (BLUE ALLIANCE · 60 HZ INPUT + VISUAL REPLICA)
        // =========================================================================

        private void TickClient()
        {
            float now = Time.unscaledTime;

            if (CurrentState == LanState.Connecting)
            {
                if (now >= nextHelloTime)
                {
                    nextHelloTime = now + 0.35f;
                    SendHelloToHost();
                }

                if ((now - lastPeerPacketTime) > 6.5f)
                {
                    Disconnect(returnToMainMenu: false);
                    SetStatus("lan_st_timeout");
                    OnLanStateChanged?.Invoke();
                }
                return;
            }

            if ((now - lastPeerPacketTime) > PeerTimeoutSec)
            {
                Disconnect(returnToMainMenu: true);
                SetStatus("lan_st_host_lost");
                OnLanStateChanged?.Invoke();
                return;
            }

            // Sample local PS5/keyboard controls every frame so edge taps are never missed
            bool inputLocked = matchManager == null ||
                               matchManager.CurrentPhase != BioBuzzMatchManager.MatchPhase.Playing ||
                               matchManager.IsLanPauseMenuOpen;
            float dz = matchManager?.BlueRobotDrive != null ? matchManager.BlueRobotDrive.StickDeadzone : 0.08f;
            RobotRemoteInputState.SampleLocalHardware(ref localClientInput, dz, inputLocked);

            // Immediate send whenever any digital button / edge counter changes (cuts action latency by up to 20 ms!)
            byte flagHash = PackClientInputFlags(in localClientInput);
            byte edgeHash = (byte)(localClientInput.ToggleDriveSeq ^
                                   (localClientInput.ToggleAutoAimSeq << 1) ^
                                   (localClientInput.ResetDefaultHeadingSeq << 2) ^
                                   (localClientInput.ZeroHeadingSeq << 3) ^
                                   (localClientInput.ScoopToggleSeq << 4) ^
                                   (localClientInput.OuttakeTapSeq << 5));
            bool immediateChange = flagHash != lastSentInputFlagHash || edgeHash != lastSentInputEdgeHash;

            if (immediateChange || now >= nextSendTime)
            {
                lastSentInputFlagHash = flagHash;
                lastSentInputEdgeHash = edgeHash;
                nextSendTime = now + SendIntervalSec;
                SendClientInputToHost();
            }
        }

        private void SmoothClientBalls()
        {
            if (CurrentState != LanState.ClientInMatch && CurrentState != LanState.ClientLobby) return;
            int count = Mathf.Min(orderedBalls.Count, MaxTrackedBalls);
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = 1f - Mathf.Exp(-26f * dt);

            for (int i = 0; i < count; i++)
            {
                if (!clientBallNeedsInterp[i]) continue;
                Rigidbody rb = orderedBalls[i];
                if (rb == null)
                {
                    clientBallNeedsInterp[i] = false;
                    continue;
                }

                Transform bt = rb.transform;
                Vector3 targetPos = clientBallTargetPos[i];
                Quaternion targetRot = clientBallTargetRot[i];

                Vector3 nextPos = Vector3.Lerp(bt.position, targetPos, t);
                Quaternion nextRot = Quaternion.Slerp(bt.rotation, targetRot, t);

                if ((nextPos - targetPos).sqrMagnitude < 0.00000025f && Quaternion.Angle(nextRot, targetRot) < 0.4f)
                {
                    bt.position = targetPos;
                    bt.rotation = targetRot;
                    clientBallNeedsInterp[i] = false;
                }
                else
                {
                    bt.position = nextPos;
                    bt.rotation = nextRot;
                }
            }
        }

        private void PollClientGameSocket()
        {
            if (gameSocket == null) return;
            Socket sock = gameSocket.Client;
            int guard = 0;
            while (sock != null && sock.Available > 0 && guard++ < 64)
            {
                try
                {
                    int len = sock.ReceiveFrom(recvBuffer, 0, recvBuffer.Length, SocketFlags.None, ref scratchRemoteEp);
                    if (len >= 5 && scratchRemoteEp is IPEndPoint sender)
                    {
                        HandleClientPacket(len, sender);
                    }
                }
                catch (SocketException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }

        private void HandleClientPacket(int dataLen, IPEndPoint sender)
        {
            readStream.Position = 0;
            if (reader.ReadUInt32() != PacketMagic) return;
            byte pktType = reader.ReadByte();

            if (pktType == PktWelcome)
            {
                byte ver = reader.ReadByte();
                if (ver != ProtocolVersion) return;
                HostTimedPk = reader.ReadBoolean();
                reader.ReadByte(); // ball count
                string hostName = reader.ReadString();

                lastPeerPacketTime = Time.unscaledTime;
                ConnectedPeerLabel = $"{hostName} ({sender.Address})";
                if (CurrentState == LanState.Connecting)
                {
                    CurrentState = LanState.ClientLobby;
                    SetStatus("lan_st_connected_wait", ConnectedPeerLabel);
                    matchManager?.PlayUiConfirm();
                    OnLanStateChanged?.Invoke();
                }
            }
            else if (pktType == PktWorldSnapshot)
            {
                lastPeerPacketTime = Time.unscaledTime;
                uint tick = reader.ReadUInt32();
                uint echoClientMs = reader.ReadUInt32();

                bool isNewer = tick > lastReceivedHostTick;
                if (isNewer)
                {
                    lastReceivedHostTick = tick;
                    uint nowMs = (uint)(Time.unscaledTimeAsDouble * 1000.0);
                    if (echoClientMs > 0 && nowMs >= echoClientMs && (nowMs - echoClientMs) < 5000)
                    {
                        float sampleRtt = nowMs - echoClientMs;
                        smoothedRttMs = smoothedRttMs <= 0.1f ? sampleRtt : Mathf.Lerp(smoothedRttMs, sampleRtt, 0.20f);
                    }
                }

                var mode = (BioBuzzMatchManager.GameMode)reader.ReadByte();
                var phase = (BioBuzzMatchManager.MatchPhase)reader.ReadByte();
                float clockSec = reader.ReadSingle();
                float countdownSec = reader.ReadSingle();
                var outcome = (BioBuzzMatchManager.MatchOutcome)reader.ReadByte();

                int redTips = reader.ReadByte();
                int redPenaltyBonus = reader.ReadUInt16();
                int redRaised = reader.ReadByte();
                int redGarden = reader.ReadByte();
                int redFouls = reader.ReadByte();
                int redCards = reader.ReadByte();
                float redNextFoul = reader.ReadByte() / 10f;
                byte redFlags = reader.ReadByte();
                int redHeld = reader.ReadByte();

                int blueTips = reader.ReadByte();
                int bluePenaltyFromRed = reader.ReadUInt16();
                int blueRaised = reader.ReadByte();
                int blueGarden = reader.ReadByte();
                int blueFouls = reader.ReadByte();
                int blueCards = reader.ReadByte();
                float blueNextFoul = reader.ReadByte() / 10f;
                byte blueFlags = reader.ReadByte();
                int blueHeld = reader.ReadByte();

                UnpackRobotFlags(redFlags, out bool redParked, out bool redOver, out bool redFull, out bool redAim, out bool redFC, out bool redScoop, out bool redSlow);
                UnpackRobotFlags(blueFlags, out bool blueParked, out bool blueOver, out bool blueFull, out bool blueAim, out bool blueFC, out bool blueScoop, out bool blueSlow);

                ReadRobotTransform(reader, out Vector3 redPos, out float redYaw, out Vector3 redVel, out float redYawRate, out float redTurret, out float redScoopDeg, out float redIntakePwr);
                ReadRobotTransform(reader, out Vector3 bluePos, out float blueYaw, out Vector3 blueVel, out float blueYawRate, out float blueTurret, out float blueScoopDeg, out float blueIntakePwr);

                float redHiveTilt = reader.ReadSingle();
                float blueHiveTilt = reader.ReadSingle();

                // Always harvest reliable EventRing entries (zero-GC reused list) even on out-of-order packets
                int ringCount = reader.ReadByte();
                scratchPendingEvents.Clear();
                for (int i = 0; i < ringCount; i++)
                {
                    var e = new NetEventEntry
                    {
                        Seq = reader.ReadUInt32(),
                        Scope = reader.ReadByte(),
                        Type = reader.ReadByte(),
                        Arg1 = reader.ReadByte(),
                        Arg2 = reader.ReadByte()
                    };
                    if (e.Seq > lastClientEventSeq)
                    {
                        scratchPendingEvents.Add(e);
                    }
                }

                // Only apply world transforms if this snapshot is strictly newer than our last applied tick
                int dirtyBallCount = reader.ReadByte();
                if (isNewer)
                {
                    bool snap = clientNeedsFirstSnap;
                    for (int k = 0; k < dirtyBallCount; k++)
                    {
                        int idx = reader.ReadByte();
                        Vector3 pos = new Vector3(DequantizePos(reader.ReadInt16()), DequantizePos(reader.ReadInt16()), DequantizePos(reader.ReadInt16()));
                        Quaternion rot = Quaternion.Euler(DequantizeAngleByte(reader.ReadByte()), DequantizeAngleByte(reader.ReadByte()), DequantizeAngleByte(reader.ReadByte()));

                        if (idx >= 0 && idx < orderedBalls.Count && orderedBalls[idx] != null)
                        {
                            clientBallTargetPos[idx] = pos;
                            clientBallTargetRot[idx] = rot;
                            Transform bt = orderedBalls[idx].transform;
                            if (snap || (bt.position - pos).sqrMagnitude > 0.36f)
                            {
                                bt.position = pos;
                                bt.rotation = rot;
                                clientBallNeedsInterp[idx] = false;
                            }
                            else
                            {
                                clientBallNeedsInterp[idx] = true;
                            }
                        }
                    }
                    clientNeedsFirstSnap = false;

                    // Feed target poses to per-frame Update() dead-reckoning & smoothers
                    matchManager?.RobotDrive?.ApplyNetworkPose(redPos, redYaw, redVel, redYawRate, redFC, redSlow, snap);
                    matchManager?.RobotShooter?.ApplyNetworkVisualState(redTurret, redScoopDeg, redIntakePwr, redHeld, redFull, redAim, redScoop, snap);

                    matchManager?.BlueRobotDrive?.ApplyNetworkPose(bluePos, blueYaw, blueVel, blueYawRate, blueFC, blueSlow, snap);
                    matchManager?.BlueRobotShooter?.ApplyNetworkVisualState(blueTurret, blueScoopDeg, blueIntakePwr, blueHeld, blueFull, blueAim, blueScoop, snap);

                    matchManager?.RedHive?.ApplyNetworkState(redHiveTilt, redTips, redRaised, snap);
                    matchManager?.BlueHive?.ApplyNetworkState(blueHiveTilt, blueTips, blueRaised, snap);

                    LanState desiredState = (phase == BioBuzzMatchManager.MatchPhase.MainMenu || phase == BioBuzzMatchManager.MatchPhase.MatchSetup)
                        ? LanState.ClientLobby
                        : LanState.ClientInMatch;
                    if (desiredState != CurrentState)
                    {
                        CurrentState = desiredState;
                        if (desiredState == LanState.ClientInMatch) SetStatus("lan_st_pk_live");
                        else SetStatus("lan_st_connected_wait", ConnectedPeerLabel);
                        OnLanStateChanged?.Invoke();
                    }

                    matchManager?.ApplyClientNetworkMatchState(
                        mode, phase, clockSec, countdownSec, outcome,
                        redTips, redPenaltyBonus, redRaised, redGarden, redParked, redFouls, redCards, redOver, redNextFoul,
                        blueTips, bluePenaltyFromRed, blueRaised, blueGarden, blueParked, blueFouls, blueCards, blueOver, blueNextFoul);
                }

                if (scratchPendingEvents.Count > 0)
                {
                    scratchPendingEvents.Sort((a, b) => a.Seq.CompareTo(b.Seq));
                    for (int i = 0; i < scratchPendingEvents.Count; i++)
                    {
                        NetEventEntry ev = scratchPendingEvents[i];
                        if (ev.Seq <= lastClientEventSeq) continue;
                        lastClientEventSeq = ev.Seq;
                        DispatchClientEvent(ev);
                    }
                }
            }
            else if (pktType == PktDisconnect)
            {
                Disconnect(returnToMainMenu: true);
                SetStatus("lan_st_host_closed");
                OnLanStateChanged?.Invoke();
            }
        }

        private void DispatchClientEvent(NetEventEntry ev)
        {
            if (ev.Scope == EvtScopeArena)
            {
                matchManager?.HandleClientArenaEvent(ev.Type, ev.Arg1, ev.Arg2);
                return;
            }

            // Mechanism audio event (Blue's own sounds + Red's shots)
            bool isRed = ev.Arg1 != 0;
            BioBuzzAudioManager audio = matchManager?.AudioManager;
            if (audio == null) return;

            if (!isRed)
            {
                switch (ev.Type)
                {
                    case VespaTurretAndShooter.MechEventLaunch: audio.PlayPollenLaunch(); break;
                    case VespaTurretAndShooter.MechEventPickup: audio.PlayPollenPickup(ev.Arg2); break;
                    case VespaTurretAndShooter.MechEventNectar: audio.PlayNectarPass(); break;
                    case VespaTurretAndShooter.MechEventScoop: audio.PlayScoopServo(ev.Arg2 != 0); break;
                    case VespaTurretAndShooter.MechEventFullLock: audio.PlayHopperFullLock(); break;
                    case VespaTurretAndShooter.MechEventSpit: audio.PlayPollenSpit(ev.Arg2 != 0); break;
                    case VespaTurretAndShooter.MechEventToggle: audio.PlayToggle(ev.Arg2 != 0); break;
                }
            }
            else if (ev.Type == VespaTurretAndShooter.MechEventLaunch)
            {
                audio.PlayPollenLaunch();
            }
        }

        private void SendHelloToHost()
        {
            if (gameSocket == null || remotePeer == null) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktHello);
            writer.Write(ProtocolVersion);
            SendBufferTo(remotePeer);
        }

        private static byte PackClientInputFlags(in RobotRemoteInputState inp)
        {
            byte flags = 0;
            if (inp.SlowHeld) flags |= 1 << 0;
            if (inp.IntakeHeld) flags |= 1 << 1;
            if (inp.FireHeld) flags |= 1 << 2;
            if (inp.OuttakeHeld) flags |= 1 << 3;
            if (inp.ScoopDownHeld) flags |= 1 << 4;
            if (inp.ScoopUpHeld) flags |= 1 << 5;
            if (inp.HasSeparateScoopUp) flags |= 1 << 6;
            return flags;
        }

        private void SendClientInputToHost()
        {
            if (gameSocket == null || remotePeer == null) return;
            clientInputSeq++;
            uint nowMs = (uint)(Time.unscaledTimeAsDouble * 1000.0);

            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktClientInput);
            writer.Write(clientInputSeq);
            writer.Write(nowMs);
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(localClientInput.Move.x * 32767f), -32767, 32767));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(localClientInput.Move.y * 32767f), -32767, 32767));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(localClientInput.Turn * 32767f), -32767, 32767));
            writer.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(localClientInput.ManualTurretDir * 127f), -127, 127));
            writer.Write(PackClientInputFlags(in localClientInput));

            writer.Write(localClientInput.ToggleDriveSeq);
            writer.Write(localClientInput.ToggleAutoAimSeq);
            writer.Write(localClientInput.ResetDefaultHeadingSeq);
            writer.Write(localClientInput.ZeroHeadingSeq);
            writer.Write(localClientInput.ScoopToggleSeq);
            writer.Write(localClientInput.OuttakeTapSeq);

            SendBufferTo(remotePeer);
        }

        // =========================================================================
        // LAN ROOM DISCOVERY LISTENER
        // =========================================================================

        private void PollDiscoverySocket()
        {
            bool changed = false;
            changed |= DrainDiscoveryUdp(discoverySocket);
            changed |= DrainDiscoveryUdp(querySocket);

            float now = Time.unscaledTime;
            for (int i = discoveredRooms.Count - 1; i >= 0; i--)
            {
                if (now - discoveredRooms[i].LastSeenTime > RoomExpireSec)
                {
                    discoveredRooms.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed) OnLanStateChanged?.Invoke();
        }

        private bool DrainDiscoveryUdp(UdpClient sock)
        {
            if (sock == null) return false;
            bool changed = false;
            int guard = 0;

            while (sock != null && sock.Available > 0 && guard++ < 24)
            {
                try
                {
                    IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = sock.Receive(ref sender);
                    if (data == null || data.Length < 6) continue;

                    using (var ms = new MemoryStream(data))
                    using (var reader = new BinaryReader(ms, Encoding.UTF8))
                    {
                        if (reader.ReadUInt32() != PacketMagic) continue;
                        byte pktType = reader.ReadByte();
                        byte ver = reader.ReadByte();
                        if (ver != ProtocolVersion) continue;

                        if (pktType == PktDiscoveryQuery)
                        {
                            // If we are Hosting, immediately reply unicast with our room beacon + echoed timestamp!
                            if (IsHosting)
                            {
                                uint queryMs = reader.ReadUInt32();
                                SendDiscoveryBeacon(unicastReplyTarget: sender, echoQueryMs: queryMs);
                            }
                            continue;
                        }

                        if (pktType != PktDiscoveryBeacon) continue;
                        if (IsHosting) continue; // Host ignores its own beacons

                        int gamePort = reader.ReadUInt16();
                        bool timedPk = reader.ReadBoolean();
                        bool inMatch = reader.ReadBoolean();
                        int playerCount = reader.ReadByte();
                        uint echoQueryMs = reader.ReadUInt32();
                        string hostName = reader.ReadString();
                        string ip = sender.Address.ToString();

                        int measuredPing = -1;
                        uint nowMs = (uint)(Time.unscaledTimeAsDouble * 1000.0);
                        if (echoQueryMs > 0 && nowMs >= echoQueryMs && (nowMs - echoQueryMs) < 3000)
                        {
                            measuredPing = (int)(nowMs - echoQueryMs);
                        }

                        // Deduplicate multi-NIC replies from the same Host (e.g. Wi-Fi 192.168.x.x + VPN 26.x.x.x + 127.0.0.1)
                        // and prefer direct RFC1918 LAN IP > loopback > virtual/VPN IP!
                        int existingIdx = discoveredRooms.FindIndex(r =>
                            r.GamePort == gamePort &&
                            (r.HostIp == ip || string.Equals(r.HostName, hostName, StringComparison.OrdinalIgnoreCase)));

                        string bestIp = ip;
                        int finalPing = measuredPing;
                        if (existingIdx >= 0)
                        {
                            var prev = discoveredRooms[existingIdx];
                            if (GetIpPreferenceRank(prev.HostIp) > GetIpPreferenceRank(ip))
                            {
                                bestIp = prev.HostIp;
                            }
                            if (finalPing < 0) finalPing = prev.PingMs;
                        }

                        var entry = new DiscoveredRoom
                        {
                            HostIp = bestIp,
                            GamePort = gamePort,
                            HostName = hostName,
                            TimedPk = timedPk,
                            InMatch = inMatch,
                            PlayerCount = playerCount,
                            PingMs = finalPing,
                            LastSeenTime = Time.unscaledTime
                        };

                        if (existingIdx >= 0)
                        {
                            var prev = discoveredRooms[existingIdx];
                            discoveredRooms[existingIdx] = entry;
                            if (prev.HostIp != entry.HostIp || prev.TimedPk != entry.TimedPk || prev.InMatch != entry.InMatch || prev.PlayerCount != entry.PlayerCount || prev.PingMs != entry.PingMs)
                            {
                                changed = true;
                            }
                        }
                        else
                        {
                            discoveredRooms.Add(entry);
                            changed = true;
                        }
                    }
                }
                catch (SocketException)
                {
                    break;
                }
            }

            return changed;
        }

        private void RefreshNetworkInterfaceTargets()
        {
            cachedLocalIps.Clear();
            cachedBroadcastIps.Clear();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    string desc = (ni.Description ?? string.Empty).ToLowerInvariant();
                    if (desc.Contains("vmware") || desc.Contains("virtualbox") || desc.Contains("hyper-v") || desc.Contains("wsl")) continue;

                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address)) continue;
                        string ipStr = ua.Address.ToString();
                        if (ipStr.StartsWith("169.254.")) continue;

                        if (!cachedLocalIps.Contains(ua.Address)) cachedLocalIps.Add(ua.Address);

                        if (ua.IPv4Mask != null)
                        {
                            byte[] ipBytes = ua.Address.GetAddressBytes();
                            byte[] maskBytes = ua.IPv4Mask.GetAddressBytes();
                            if (ipBytes.Length == 4 && maskBytes.Length == 4)
                            {
                                byte[] bcastBytes = new byte[4];
                                for (int k = 0; k < 4; k++)
                                {
                                    bcastBytes[k] = (byte)(ipBytes[k] | (byte)~maskBytes[k]);
                                }
                                IPAddress bcast = new IPAddress(bcastBytes);
                                if (!cachedBroadcastIps.Contains(bcast)) cachedBroadcastIps.Add(bcast);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // =========================================================================
        // HELPERS & SERIALIZATION
        // =========================================================================

        private void SubscribeHostEvents()
        {
            if (eventsSubscribed || matchManager == null) return;
            eventsSubscribed = true;
            matchManager.OnArenaNetworkEvent += PushHostArenaEvent;
            matchManager.OnPhaseChanged += HandleHostPhaseChanged;
            if (matchManager.RobotShooter != null) matchManager.RobotShooter.OnMechanismEvent += PushHostMechEvent;
            if (matchManager.BlueRobotShooter != null) matchManager.BlueRobotShooter.OnMechanismEvent += PushHostMechEvent;
        }

        private void UnsubscribeHostEvents()
        {
            if (!eventsSubscribed || matchManager == null) return;
            eventsSubscribed = false;
            matchManager.OnArenaNetworkEvent -= PushHostArenaEvent;
            matchManager.OnPhaseChanged -= HandleHostPhaseChanged;
            if (matchManager.RobotShooter != null) matchManager.RobotShooter.OnMechanismEvent -= PushHostMechEvent;
            if (matchManager.BlueRobotShooter != null) matchManager.BlueRobotShooter.OnMechanismEvent -= PushHostMechEvent;
        }

        private void HandleHostPhaseChanged(BioBuzzMatchManager.MatchPhase _)
        {
            if (IsHosting) hostForceFullBalls = true;
        }

        private void PushHostArenaEvent(byte evtType, byte arg1, byte arg2)
        {
            if (!IsHosting) return;
            PushEventRing(EvtScopeArena, evtType, arg1, arg2);
        }

        private void PushHostMechEvent(bool isRed, byte mechEvt, byte arg)
        {
            if (!IsHosting) return;
            PushEventRing(EvtScopeMech, mechEvt, (byte)(isRed ? 1 : 0), arg);
        }

        private void PushEventRing(byte scope, byte type, byte arg1, byte arg2)
        {
            uint seq = nextHostEventSeq++;
            hostEventRing[seq % EventRingCapacity] = new NetEventEntry
            {
                Seq = seq,
                Scope = scope,
                Type = type,
                Arg1 = arg1,
                Arg2 = arg2
            };
        }

        private void CacheOrderedBalls()
        {
            orderedBalls.Clear();
            Rigidbody[] all = FindObjectsByType<Rigidbody>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].gameObject.name;
                if (n.StartsWith("Pollen_") || n.StartsWith("Nectar_"))
                {
                    orderedBalls.Add(all[i]);
                }
            }
            orderedBalls.Sort((a, b) => string.CompareOrdinal(a.gameObject.name, b.gameObject.name));
        }

        private void SendDisconnectPacketIfPeer()
        {
            if (gameSocket == null || remotePeer == null) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktDisconnect);
            SendBufferTo(remotePeer);
        }

        private void SendBufferTo(IPEndPoint target)
        {
            if (gameSocket == null || target == null) return;
            try
            {
                byte[] buf = writeStream.GetBuffer();
                int len = (int)writeStream.Length;
                gameSocket.Send(buf, len, target);
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
        }

        private void CloseAllSockets()
        {
            CloseSocket(ref gameSocket);
            CloseSocket(ref discoverySocket);
            CloseSocket(ref querySocket);
        }

        private static void CloseSocket(ref UdpClient sock)
        {
            if (sock == null) return;
            try { sock.Close(); } catch { }
            try { sock.Dispose(); } catch { }
            sock = null;
        }

        private static void ConfigureGameSocket(UdpClient udp)
        {
            DisableWindowsConnReset(udp);
            try
            {
                udp.Client.ReceiveBufferSize = 262144;
                udp.Client.SendBufferSize = 262144;
                udp.DontFragment = true;
            }
            catch { }
        }

        private static void DisableWindowsConnReset(UdpClient udp)
        {
            try
            {
                udp.Client.IOControl(SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
            }
            catch { }
        }

        private static byte PackRobotFlags(bool parked, bool overloaded, VespaDrivetrainController drive, VespaTurretAndShooter shooter)
        {
            byte f = 0;
            if (parked) f |= 1 << 0;
            if (overloaded) f |= 1 << 1;
            if (shooter != null && shooter.IsConfirmedBallsFull) f |= 1 << 2;
            if (shooter != null && shooter.IsAutoAimEnabled) f |= 1 << 3;
            if (drive != null && drive.IsFieldCentric) f |= 1 << 4;
            if (shooter != null && shooter.IsScoopDeployed) f |= 1 << 5;
            if (drive != null && drive.IsSlowMode) f |= 1 << 6;
            return f;
        }

        private static void UnpackRobotFlags(byte f, out bool parked, out bool overloaded, out bool full, out bool aim, out bool fieldCentric, out bool scoopDep, out bool slow)
        {
            parked = (f & (1 << 0)) != 0;
            overloaded = (f & (1 << 1)) != 0;
            full = (f & (1 << 2)) != 0;
            aim = (f & (1 << 3)) != 0;
            fieldCentric = (f & (1 << 4)) != 0;
            scoopDep = (f & (1 << 5)) != 0;
            slow = (f & (1 << 6)) != 0;
        }

        private void WriteRobotTransform(VespaDrivetrainController drive, VespaTurretAndShooter shooter)
        {
            Vector3 p = drive != null ? drive.transform.position : Vector3.zero;
            float yaw = drive != null ? drive.transform.eulerAngles.y : 0f;
            Vector3 vel = drive != null ? drive.HorizontalVelocity : Vector3.zero;
            float yawRate = drive != null ? drive.YawRateRad : 0f;
            float turret = shooter != null ? shooter.CurrentTurretYawDeg : 0f;
            float scoop = shooter != null ? shooter.CurrentScoopAngleDeg : 0f;
            float intakePwr = shooter != null ? shooter.CurrentIntakePower : 0f;

            writer.Write(p.x);
            writer.Write(p.z);
            writer.Write(yaw);
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(vel.x * 1000f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(vel.z * 1000f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(yawRate * 1000f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(turret * 10f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(scoop * 100f), -32000, 32000));
            writer.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(intakePwr * 100f), -127, 127));
        }

        private static void ReadRobotTransform(
            BinaryReader reader,
            out Vector3 pos,
            out float yaw,
            out Vector3 vel,
            out float yawRate,
            out float turretYaw,
            out float scoopDeg,
            out float intakePower)
        {
            float px = reader.ReadSingle();
            float pz = reader.ReadSingle();
            pos = new Vector3(px, 0.002f, pz);
            yaw = reader.ReadSingle();
            vel = new Vector3(reader.ReadInt16() / 1000f, 0f, reader.ReadInt16() / 1000f);
            yawRate = reader.ReadInt16() / 1000f;
            turretYaw = reader.ReadInt16() / 10f;
            scoopDeg = reader.ReadInt16() / 100f;
            intakePower = reader.ReadSByte() / 100f;
        }

        private static short QuantizePos(float meters) => (short)Mathf.Clamp(Mathf.RoundToInt(meters * 8000f), -32767, 32767);
        private static float DequantizePos(short q) => q / 8000f;
        private static byte QuantizeAngleByte(float deg) => (byte)(Mathf.RoundToInt(Mathf.Repeat(deg, 360f) / 360f * 255f) & 0xFF);
        private static float DequantizeAngleByte(byte b) => (b / 255f) * 360f;

        private static int GetIpPreferenceRank(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return 0;
            if (ip.StartsWith("192.168.")) return 4;
            if (ip.StartsWith("10.")) return 3;
            if (ip.StartsWith("172.")) return 3;
            if (ip == "127.0.0.1") return 2;
            return 1;
        }

        private static string DetectLocalLanIpDisplay()
        {
            var lanIps = new List<string>();
            var otherIps = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    string desc = (ni.Description ?? string.Empty).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("hyper-v") || desc.Contains("wsl")) continue;

                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                        {
                            string s = ua.Address.ToString();
                            if (s.StartsWith("169.254.")) continue;
                            bool isPrivateLan = s.StartsWith("192.168.") || s.StartsWith("10.") || s.StartsWith("172.");
                            if (isPrivateLan)
                            {
                                if (!lanIps.Contains(s)) lanIps.Add(s);
                            }
                            else if (!otherIps.Contains(s))
                            {
                                otherIps.Add(s);
                            }
                        }
                    }
                }
            }
            catch { }

            if (lanIps.Count > 0) return string.Join(" / ", lanIps);
            if (otherIps.Count > 0) return string.Join(" / ", otherIps);
            return "127.0.0.1";
        }
    }
}
