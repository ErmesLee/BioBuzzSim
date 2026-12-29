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
    /// Zero-dependency Host-Authoritative 50 Hz (FixedUpdate-locked) LAN UDP multiplayer manager
    /// supporting up to 2v2 (1v1 / 2v1 / 1v2 / 2v2) with selectable Red 1 / Red 2 / Blue 1 / Blue 2 slots:
    /// - Host simulates all active robots (1..4), all 56 balls, both Hives, and per-robot G407 fouls & DQ.
    /// - Up to 3 LAN Clients stream 50 Hz + immediate-edge PS5/keyboard inputs (~25 B) and smoothly
    ///   dead-reckon/interpolate Host's delta-compressed world snapshots (~200–360 B) at full monitor FPS.
    /// - Players freely pick or switch any empty alliance slot in the lobby; Host can start once BOTH
    ///   Red and Blue alliances have at least 1 player.
    /// - Built-in Minecraft-style UDP LAN room discovery (port 47778, silenced during active matches)
    ///   plus manual IP fallback (port 47777) and 127.0.0.1 loopback testing.
    /// </summary>
    public class BioBuzzLanManager : MonoBehaviour
    {
        public const int DefaultGamePort = 47777;
        public const int DiscoveryPort = 47778;
        public const int MaxSlots = 4; // 0=Red1, 1=Red2, 2=Blue1, 3=Blue2
        private const string MulticastGroupIpAddress = "224.0.2.69";
        private const uint PacketMagic = 0x42425A35; // "BBZ5"
        private const byte ProtocolVersion = 5;

        private const byte PktHello = 1;
        private const byte PktWelcome = 2;
        private const byte PktClientInput = 3;
        private const byte PktWorldSnapshot = 4;
        private const byte PktDisconnect = 5;
        private const byte PktDiscoveryBeacon = 6;
        private const byte PktDiscoveryQuery = 7;
        private const byte PktSelectSlot = 8;
        private const byte PktLobbyRoster = 9;
        private const byte PktSelectVariant = 10;

        private const byte EvtScopeArena = 0;
        private const byte EvtScopeMech = 1;

        private const float SendIntervalSec = 1f / 50f;
        private const float BeaconIntervalSec = 1.00f;
        private const float RosterHeartbeatSec = 0.50f;
        private const float ActiveQueryIntervalSec = 1.50f;
        private const float PeerTimeoutSec = 5.0f;
        private const float RoomExpireSec = 3.5f;
        private const int EventRingCapacity = 16;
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
            public int MaxPlayers;
            public int PingMs;
            public float LastSeenTime;
        }

        public struct SlotRosterInfo
        {
            public bool Occupied;
            public bool IsHost;
            public string PlayerName;
            public int PingMs;
            public VespaRobotVariant Variant;
        }

        private struct HostSlotEntry
        {
            public bool Occupied;
            public bool IsHost;
            public IPEndPoint Peer;
            public string PlayerName;
            public uint LastInputSeq;
            public uint LastEchoClientTimeMs;
            public float LastPacketTime;
            public int PingMs;
            public VespaRobotVariant Variant;

            public void Clear()
            {
                Occupied = false;
                IsHost = false;
                Peer = null;
                PlayerName = string.Empty;
                LastInputSeq = 0;
                LastEchoClientTimeMs = 0;
                LastPacketTime = 0f;
                PingMs = 0;
                Variant = VespaRobotVariant.VespaGen1;
            }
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
        private IPEndPoint clientHostPeer;
        private int activeGamePort = DefaultGamePort;

        private readonly HostSlotEntry[] hostSlots = new HostSlotEntry[MaxSlots];
        private readonly SlotRosterInfo[] syncedRoster = new SlotRosterInfo[MaxSlots];

        private readonly List<Rigidbody> orderedBalls = new List<Rigidbody>(MaxTrackedBalls);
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

        // Host delta-compressed ball tracking (~70% smaller Wi-Fi UDP packets)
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
        private byte lastSentInputEdgeHash;
        private byte lastSentInputFlagHash;

        private RobotRemoteInputState localClientInput;
        private uint clientInputSeq;
        private uint hostTick;
        private float nextSendTime;
        private float lastHostSnapSentTime;
        private float nextRosterHeartbeatTime;
        private float nextHelloTime;
        private float nextBeaconTime;
        private float nextQueryTime;
        private float lastHostPacketTimeOnClient;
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
        public bool IsInRoom => IsHosting || CurrentState == LanState.ClientLobby || CurrentState == LanState.ClientInMatch;
        public bool IsBrowsingRooms => isBrowsingRooms && !IsHosting && !IsClient;
        public int ActiveGamePort => activeGamePort;
        public bool HostTimedPk { get; private set; } = true;
        public int LocalSlotIndex { get; private set; } = 0;
        public int PingMs => Mathf.RoundToInt(smoothedRttMs);

        public int RedOccupiedCount
        {
            get
            {
                int c = 0;
                if (GetSlotInfo(0).Occupied) c++;
                if (GetSlotInfo(1).Occupied) c++;
                return c;
            }
        }

        public int BlueOccupiedCount
        {
            get
            {
                int c = 0;
                if (GetSlotInfo(2).Occupied) c++;
                if (GetSlotInfo(3).Occupied) c++;
                return c;
            }
        }

        public int OccupiedPlayerCount => RedOccupiedCount + BlueOccupiedCount;

        public byte ActiveSlotMask
        {
            get
            {
                byte mask = 0;
                for (int s = 0; s < MaxSlots; s++)
                {
                    if (GetSlotInfo(s).Occupied) mask |= (byte)(1 << s);
                }
                return mask;
            }
        }

        public bool CanHostStartMatch =>
            IsHosting &&
            CurrentState != LanState.HostingInMatch &&
            RedOccupiedCount >= 1 &&
            BlueOccupiedCount >= 1;

        private string statusKey = "lan_st_idle";
        private object[] statusArgs = Array.Empty<object>();
        public string StatusMessage => BioBuzzLocalization.F(statusKey, statusArgs);
        public string LocalIpDisplay { get; private set; } = "127.0.0.1";
        public string ConnectedPeerLabel { get; private set; } = string.Empty;
        public string LastTargetIp => PlayerPrefs.GetString(LastIpPrefsKey, "127.0.0.1");
        public IReadOnlyList<DiscoveredRoom> DiscoveredRooms => discoveredRooms;

        public event Action OnLanStateChanged;

        public SlotRosterInfo GetSlotInfo(int slot)
        {
            if (slot < 0 || slot >= MaxSlots) return default;
            if (IsHosting)
            {
                return new SlotRosterInfo
                {
                    Occupied = hostSlots[slot].Occupied,
                    IsHost = hostSlots[slot].IsHost,
                    PlayerName = hostSlots[slot].PlayerName ?? string.Empty,
                    PingMs = hostSlots[slot].PingMs,
                    Variant = hostSlots[slot].Variant
                };
            }
            return syncedRoster[slot];
        }

        private void SetStatus(string key, params object[] args)
        {
            statusKey = key;
            statusArgs = args ?? Array.Empty<object>();
        }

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
            SendDisconnectPacketIfPeer();
            if (CurrentState != LanState.Idle)
            {
                Application.runInBackground = savedRunInBackground;
            }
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
            if (IsHosting && HasAnyRemoteClient())
            {
                PollHostGameSocket();
                SendWorldSnapshotToAllClients();
                lastHostSnapSentTime = Time.unscaledTime;
            }
        }

        private void Update()
        {
            if (IsBrowsingRooms || (IsHosting && CurrentState != LanState.HostingInMatch))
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
            if (IsHosting && CurrentState != LanState.HostingInMatch)
            {
                matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                BroadcastLobbyRosterToAllClients();
            }
            OnLanStateChanged?.Invoke();
        }

        public bool TrySelectSlot(int desiredSlot)
        {
            if (desiredSlot < 0 || desiredSlot >= MaxSlots) return false;
            if (IsInLanMatch) return false;

            if (IsHosting)
            {
                if (desiredSlot == LocalSlotIndex) return true;
                if (hostSlots[desiredSlot].Occupied) return false;

                HostSlotEntry prev = hostSlots[LocalSlotIndex];
                hostSlots[LocalSlotIndex].Clear();
                hostSlots[desiredSlot] = prev;
                LocalSlotIndex = desiredSlot;

                matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                matchManager?.EnsureSlotRobotVariant(LocalSlotIndex, prev.Variant, resetBallsAfterSwap: true);
                SubscribeHostEvents();
                RefreshHostLobbyStateAndStatus();
                BroadcastLobbyRosterToAllClients();
                OnLanStateChanged?.Invoke();
                return true;
            }

            if (CurrentState == LanState.ClientLobby)
            {
                if (desiredSlot == LocalSlotIndex) return true;
                if (syncedRoster[desiredSlot].Occupied) return false;
                SendSelectSlotToHost((byte)desiredSlot);
                return true;
            }

            return false;
        }

        public void SetLocalRobotVariant(VespaRobotVariant variant)
        {
            matchManager?.SetSelectedRobotVariant(variant, playSound: false);
            if (IsInLanMatch) return;

            if (IsHosting)
            {
                hostSlots[LocalSlotIndex].Variant = variant;
                matchManager?.EnsureSlotRobotVariant(LocalSlotIndex, variant, resetBallsAfterSwap: true);
                SubscribeHostEvents();
                BroadcastLobbyRosterToAllClients();
                SendWorldSnapshotToAllClients();
                OnLanStateChanged?.Invoke();
            }
            else if (CurrentState == LanState.ClientLobby)
            {
                SendSelectVariantToHost((byte)variant);
                OnLanStateChanged?.Invoke();
            }
        }

        public void StartRoomBrowser()
        {
            isBrowsingRooms = true;
            RefreshNetworkInterfaceTargets();
            isBrowsingRooms = false;
            CloseSocket(ref querySocket);
            EnsureDiscoverySocketOpen();
            nextQueryTime = 0f;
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
                isBrowsingRooms = false;
            CloseSocket(ref querySocket);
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
                querySocket = new UdpClient(0);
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

            isBrowsingRooms = false;
            CloseSocket(ref querySocket);
            EnsureDiscoverySocketOpen();

            savedRunInBackground = Application.runInBackground;
            Application.runInBackground = true;

            for (int s = 0; s < MaxSlots; s++) hostSlots[s].Clear();
            LocalSlotIndex = 0; // Host starts in Red 1, freely switchable to any empty slot
            VespaRobotVariant hostVar = matchManager != null ? matchManager.SelectedRobotVariant : VespaRobotVariant.VespaGen1;
            hostSlots[0] = new HostSlotEntry
            {
                Occupied = true,
                IsHost = true,
                Peer = null,
                PlayerName = GetLocalPlayerName(),
                LastPacketTime = Time.unscaledTime,
                PingMs = 0,
                Variant = hostVar
            };

            hostTick = 0;
            smoothedRttMs = 0f;
            hostForceFullBalls = true;
            ballRefreshCursor = 0;
            Array.Clear(hostEventRing, 0, hostEventRing.Length);
            nextHostEventSeq = 1;

            CurrentState = LanState.HostingWaiting;
            SetStatus("lan_st_hosting", LocalIpDisplay, port);
            ConnectedPeerLabel = string.Empty;
            nextBeaconTime = 0f;
            nextRosterHeartbeatTime = 0f;

            matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
            matchManager?.EnsureSlotRobotVariant(0, hostVar, resetBallsAfterSwap: true);
            SubscribeHostEvents();
            OnLanStateChanged?.Invoke();
            return true;
        }

        public bool StartClient(string hostIp, int port = DefaultGamePort)
        {
            StopRoomBrowser();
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
                gameSocket = new UdpClient(0);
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

            clientHostPeer = new IPEndPoint(parsedIp, port);
            activeGamePort = port;
            localClientInput = default;
            clientInputSeq = 0;
            lastClientEventSeq = 0;
            lastReceivedHostTick = 0;
            lastSentInputEdgeHash = 0;
            lastSentInputFlagHash = 0;
            clientNeedsFirstSnap = true;
            LocalSlotIndex = 2; // Will be updated authoritatively by PktWelcome
            Array.Clear(syncedRoster, 0, syncedRoster.Length);
            Array.Clear(clientBallNeedsInterp, 0, clientBallNeedsInterp.Length);
            smoothedRttMs = 0f;
            lastHostPacketTimeOnClient = Time.unscaledTime;
            nextHelloTime = 0f;

            matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.ClientBlue, HostTimedPk, LocalSlotIndex, 0x05);

            CurrentState = LanState.Connecting;
            SetStatus("lan_st_connecting", parsedIp, port);
            ConnectedPeerLabel = $"{parsedIp}:{port}";
            OnLanStateChanged?.Invoke();
            return true;
        }

        public void HostStartMatch()
        {
            if (!IsHosting) return;
            if (CurrentState != LanState.HostingInMatch && !CanHostStartMatch) return;

            CurrentState = LanState.HostingInMatch;
            SetStatus(HostTimedPk ? "lan_st_pk_live" : "lan_st_free_live");
            for (int s = 0; s < MaxSlots; s++)
            {
                if (hostSlots[s].Occupied)
                {
                    matchManager?.EnsureSlotRobotVariant(s, hostSlots[s].Variant, resetBallsAfterSwap: false);
                }
            }
            matchManager?.StartLanMatchAsHost(HostTimedPk, LocalSlotIndex, ActiveSlotMask);
            SubscribeHostEvents();
            hostForceFullBalls = true;
            BroadcastLobbyRosterToAllClients();
            SendWorldSnapshotToAllClients();
            lastHostSnapSentTime = Time.unscaledTime;
            OnLanStateChanged?.Invoke();
        }

        public void HostReturnToLobby()
        {
            if (!IsHosting) return;
            if (matchManager != null)
            {
                matchManager.ShowMainMenu(snapCamera: false);
                matchManager.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
            }
            RefreshHostLobbyStateAndStatus();
            hostForceFullBalls = true;
            BroadcastLobbyRosterToAllClients();
            SendWorldSnapshotToAllClients();
            OnLanStateChanged?.Invoke();
        }

        public void Disconnect(bool returnToMainMenu = false)
        {
            bool wasActive = CurrentState != LanState.Idle;
            SendDisconnectPacketIfPeer();
            CloseSocket(ref gameSocket);
            if (returnToMainMenu)
            {
                isBrowsingRooms = false;
                CloseSocket(ref querySocket);
            }
            if (!isBrowsingRooms)
            {
                CloseSocket(ref discoverySocket);
            }

            clientHostPeer = null;
            for (int s = 0; s < MaxSlots; s++)
            {
                hostSlots[s].Clear();
                syncedRoster[s] = default;
            }
            LocalSlotIndex = 0;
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
        // HOST LOOP (AUTHORITATIVE 4-SLOT 2v2 SIMULATION)
        // =========================================================================

        private void TickHost()
        {
            float now = Time.unscaledTime;

            // Broadcast LAN discovery beacon ONLY while in lobby with open slots (< 4 players).
            // Never emit multicast/broadcast during an active match (prevents Wi-Fi DTIM ping spikes).
            if (CurrentState != LanState.HostingInMatch && OccupiedPlayerCount < MaxSlots && now >= nextBeaconTime)
            {
                nextBeaconTime = now + BeaconIntervalSec;
                SendDiscoveryBeacon(unicastReplyTarget: null, echoQueryMs: 0);
            }

            // Check per-client timeouts across all remote slots
            bool anyTimedOut = false;
            for (int s = 0; s < MaxSlots; s++)
            {
                if (!hostSlots[s].Occupied || hostSlots[s].IsHost) continue;
                if ((now - hostSlots[s].LastPacketTime) > PeerTimeoutSec)
                {
                    RemoveRemoteClientAtSlot(s);
                    anyTimedOut = true;
                }
            }

            if (anyTimedOut)
            {
                if (CurrentState == LanState.HostingInMatch && (RedOccupiedCount == 0 || BlueOccupiedCount == 0))
                {
                    // Return cleanly to lobby if an entire alliance disconnected mid-match
                    matchManager?.ShowMainMenu(snapCamera: false);
                    matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                    RefreshHostLobbyStateAndStatus();
                }
                else if (CurrentState == LanState.HostingInMatch)
                {
                    // 2v2 / 2v1 partial drop: physically remove dropped slot without resetting active match
                    matchManager?.ApplyMidMatchActiveSlotMask(ActiveSlotMask);
                }
                else if (CurrentState != LanState.HostingInMatch)
                {
                    matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                    RefreshHostLobbyStateAndStatus();
                }
                BroadcastLobbyRosterToAllClients();
                OnLanStateChanged?.Invoke();
            }

            if (CurrentState != LanState.HostingInMatch && HasAnyRemoteClient() && now >= nextRosterHeartbeatTime)
            {
                nextRosterHeartbeatTime = now + RosterHeartbeatSec;
                BroadcastLobbyRosterToAllClients();
            }

            // Safety fallback if FixedUpdate didn't fire recently
            if (HasAnyRemoteClient() && (now - lastHostSnapSentTime) >= 0.05f)
            {
                SendWorldSnapshotToAllClients();
                lastHostSnapSentTime = now;
            }
        }

        private void RefreshHostLobbyStateAndStatus()
        {
            if (CanHostStartMatch)
            {
                CurrentState = LanState.HostingConnected;
                SetStatus("lan_st_ready_2v2", RedOccupiedCount, BlueOccupiedCount);
            }
            else if (HasAnyRemoteClient())
            {
                CurrentState = LanState.HostingWaiting;
                SetStatus("lan_st_need_both_sides", RedOccupiedCount, BlueOccupiedCount);
            }
            else
            {
                CurrentState = LanState.HostingWaiting;
                SetStatus("lan_st_hosting", LocalIpDisplay, activeGamePort);
            }
        }

        private void RemoveRemoteClientAtSlot(int slot)
        {
            hostSlots[slot].Clear();
            matchManager?.GetSlotDrive(slot)?.ResetRemoteEdgeState();
            matchManager?.GetSlotShooter(slot)?.ResetRemoteEdgeState();
        }

        private bool HasAnyRemoteClient()
        {
            for (int s = 0; s < MaxSlots; s++)
            {
                if (hostSlots[s].Occupied && !hostSlots[s].IsHost && hostSlots[s].Peer != null) return true;
            }
            return false;
        }

        private int FindSlotByPeer(IPEndPoint sender)
        {
            if (sender == null) return -1;
            for (int s = 0; s < MaxSlots; s++)
            {
                if (hostSlots[s].Occupied && !hostSlots[s].IsHost && hostSlots[s].Peer != null && hostSlots[s].Peer.Equals(sender))
                {
                    return s;
                }
            }
            return -1;
        }

        private int PickBalancedOpenSlot()
        {
            // Prefer the alliance with fewer players (so 2nd player auto-lands on the opposite side for instant 1v1!)
            int[] order = BlueOccupiedCount <= RedOccupiedCount
                ? new[] { 2, 3, 0, 1 }
                : new[] { 0, 1, 2, 3 };
            for (int i = 0; i < order.Length; i++)
            {
                if (!hostSlots[order[i]].Occupied) return order[i];
            }
            return -1;
        }

        private void PollHostGameSocket()
        {
            if (gameSocket == null) return;
            Socket sock = gameSocket.Client;
            int guard = 0;
            while (sock != null && sock.Available > 0 && guard++ < 96)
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
                catch (IOException)
                {
                    continue;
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

                string clientName = readStream.Position < dataLen ? reader.ReadString() : sender.Address.ToString();
                byte rawClientVar = readStream.Position < dataLen ? reader.ReadByte() : (byte)0;
                VespaRobotVariant clientVariant = rawClientVar < BioBuzzMatchManager.RobotVariantCount
                    ? (VespaRobotVariant)rawClientVar
                    : VespaRobotVariant.VespaGen1;
                if (string.IsNullOrWhiteSpace(clientName)) clientName = sender.Address.ToString();
                if (clientName.Length > 20) clientName = clientName.Substring(0, 20);

                int existingSlot = FindSlotByPeer(sender);
                if (existingSlot >= 0)
                {
                    hostSlots[existingSlot].LastPacketTime = Time.unscaledTime;
                    if (CurrentState != LanState.HostingInMatch)
                    {
                        hostSlots[existingSlot].Variant = clientVariant;
                        matchManager?.EnsureSlotRobotVariant(existingSlot, clientVariant, resetBallsAfterSwap: false);
                        SubscribeHostEvents();
                    }
                    SendWelcome(hostSlots[existingSlot].Peer, existingSlot);
                    BroadcastLobbyRosterToAllClients();
                    return;
                }

                // Reject new joins while room is full or already in active match
                if (CurrentState == LanState.HostingInMatch) return;
                int assignedSlot = PickBalancedOpenSlot();
                if (assignedSlot < 0) return;

                IPEndPoint peerCopy = new IPEndPoint(sender.Address, sender.Port);
                hostSlots[assignedSlot] = new HostSlotEntry
                {
                    Occupied = true,
                    IsHost = false,
                    Peer = peerCopy,
                    PlayerName = clientName,
                    LastInputSeq = 0,
                    LastEchoClientTimeMs = 0,
                    LastPacketTime = Time.unscaledTime,
                    PingMs = 0,
                    Variant = clientVariant
                };

                ConnectedPeerLabel = $"{clientName} ({sender.Address})";
                hostForceFullBalls = true;

                matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                matchManager?.EnsureSlotRobotVariant(assignedSlot, clientVariant, resetBallsAfterSwap: true);
                SubscribeHostEvents();
                RefreshHostLobbyStateAndStatus();

                SendWelcome(peerCopy, assignedSlot);
                BroadcastLobbyRosterToAllClients();
                SendWorldSnapshotToAllClients();
                lastHostSnapSentTime = Time.unscaledTime;

                matchManager?.PlayUiConfirm();
                OnLanStateChanged?.Invoke();
            }
            else if (pktType == PktSelectSlot)
            {
                if (dataLen < 6 || CurrentState == LanState.HostingInMatch) return;
                int curSlot = FindSlotByPeer(sender);
                if (curSlot < 0) return;
                hostSlots[curSlot].LastPacketTime = Time.unscaledTime;

                int desiredSlot = reader.ReadByte();
                if (desiredSlot < 0 || desiredSlot >= MaxSlots || desiredSlot == curSlot) return;
                if (hostSlots[desiredSlot].Occupied) return;

                HostSlotEntry moved = hostSlots[curSlot];
                RemoveRemoteClientAtSlot(curSlot);
                hostSlots[desiredSlot] = moved;
                hostSlots[desiredSlot].LastInputSeq = 0;

                matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                matchManager?.EnsureSlotRobotVariant(desiredSlot, moved.Variant, resetBallsAfterSwap: true);
                SubscribeHostEvents();
                RefreshHostLobbyStateAndStatus();

                SendWelcome(moved.Peer, desiredSlot);
                BroadcastLobbyRosterToAllClients();
                matchManager?.PlayUiClick();
                OnLanStateChanged?.Invoke();
            }
            else if (pktType == PktSelectVariant)
            {
                if (dataLen < 6 || CurrentState == LanState.HostingInMatch) return;
                int curSlot = FindSlotByPeer(sender);
                if (curSlot < 0) return;
                hostSlots[curSlot].LastPacketTime = Time.unscaledTime;

                byte rawDesVar = reader.ReadByte();
                VespaRobotVariant desiredVar = rawDesVar < BioBuzzMatchManager.RobotVariantCount
                    ? (VespaRobotVariant)rawDesVar
                    : VespaRobotVariant.VespaGen1;
                if (hostSlots[curSlot].Variant == desiredVar) return;

                hostSlots[curSlot].Variant = desiredVar;
                matchManager?.EnsureSlotRobotVariant(curSlot, desiredVar, resetBallsAfterSwap: true);
                SubscribeHostEvents();
                BroadcastLobbyRosterToAllClients();
                SendWorldSnapshotToAllClients();
                OnLanStateChanged?.Invoke();
            }
            else if (pktType == PktClientInput)
            {
                if (dataLen < 29) return;
                int slot = FindSlotByPeer(sender);
                if (slot < 0) return;

                hostSlots[slot].LastPacketTime = Time.unscaledTime;
                uint seq = reader.ReadUInt32();
                if (seq <= hostSlots[slot].LastInputSeq) return;
                hostSlots[slot].LastInputSeq = seq;

                hostSlots[slot].LastEchoClientTimeMs = reader.ReadUInt32();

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
                inp.AutoFaceHeld = (flags & (1 << 7)) != 0;

                inp.ToggleDriveSeq = reader.ReadByte();
                inp.ToggleAutoAimSeq = reader.ReadByte();
                inp.ResetDefaultHeadingSeq = reader.ReadByte();
                inp.ZeroHeadingSeq = reader.ReadByte();
                inp.ScoopToggleSeq = reader.ReadByte();
                inp.OuttakeTapSeq = reader.ReadByte();
                inp.RpmDownSeq = reader.ReadByte();
                inp.RpmUpSeq = reader.ReadByte();

                matchManager?.GetSlotDrive(slot)?.SetRemoteInput(in inp);
                matchManager?.GetSlotShooter(slot)?.SetRemoteInput(in inp);
            }
            else if (pktType == PktDisconnect)
            {
                int slot = FindSlotByPeer(sender);
                if (slot < 0) return;

                RemoveRemoteClientAtSlot(slot);
                if (CurrentState == LanState.HostingInMatch && (RedOccupiedCount == 0 || BlueOccupiedCount == 0))
                {
                    matchManager?.ShowMainMenu(snapCamera: false);
                    matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                    RefreshHostLobbyStateAndStatus();
                }
                else if (CurrentState == LanState.HostingInMatch)
                {
                    matchManager?.ApplyMidMatchActiveSlotMask(ActiveSlotMask);
                }
                else if (CurrentState != LanState.HostingInMatch)
                {
                    matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.HostRed, HostTimedPk, LocalSlotIndex, ActiveSlotMask);
                    RefreshHostLobbyStateAndStatus();
                }
                BroadcastLobbyRosterToAllClients();
                OnLanStateChanged?.Invoke();
            }
        }

        private void SendWelcome(IPEndPoint target, int assignedSlot)
        {
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktWelcome);
            writer.Write(ProtocolVersion);
            writer.Write(HostTimedPk);
            writer.Write((byte)assignedSlot);
            writer.Write(ActiveSlotMask);
            writer.Write(GetLocalPlayerName());
            SendBufferTo(target);
        }

        private void BroadcastLobbyRosterToAllClients()
        {
            if (gameSocket == null || !IsHosting) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktLobbyRoster);
            writer.Write(HostTimedPk);
            writer.Write(ActiveSlotMask);
            int recipientSlotOffset = (int)writeStream.Position;
            writer.Write((byte)0); // Patched per recipient so a dropped PktWelcome self-heals immediately
            for (int s = 0; s < MaxSlots; s++)
            {
                writer.Write(hostSlots[s].Occupied);
                writer.Write(hostSlots[s].IsHost);
                writer.Write((ushort)Mathf.Clamp(hostSlots[s].PingMs, 0, 9999));
                writer.Write(hostSlots[s].PlayerName ?? string.Empty);
                writer.Write((byte)hostSlots[s].Variant);
            }

            byte[] buf = writeStream.GetBuffer();
            int len = (int)writeStream.Length;
            for (int s = 0; s < MaxSlots; s++)
            {
                if (hostSlots[s].Occupied && !hostSlots[s].IsHost && hostSlots[s].Peer != null)
                {
                    buf[recipientSlotOffset] = (byte)s;
                    SendRawTo(buf, len, hostSlots[s].Peer);
                }
            }
        }

        private void SendDiscoveryBeacon(IPEndPoint unicastReplyTarget = null, uint echoQueryMs = 0)
        {
            UdpClient senderSock = gameSocket ?? discoverySocket;
            if (senderSock == null) return;

            bool inMatchOrFull = CurrentState == LanState.HostingInMatch || OccupiedPlayerCount >= MaxSlots;
            byte playerCount = (byte)Mathf.Clamp(OccupiedPlayerCount, 1, MaxSlots);

            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktDiscoveryBeacon);
            writer.Write(ProtocolVersion);
            writer.Write((ushort)activeGamePort);
            writer.Write(HostTimedPk);
            writer.Write(inMatchOrFull);
            writer.Write(playerCount);
            writer.Write((byte)MaxSlots);
            writer.Write(echoQueryMs);
            writer.Write(GetLocalPlayerName());
            byte[] payload = writeStream.ToArray();

            if (unicastReplyTarget != null)
            {
                try { senderSock.Send(payload, payload.Length, unicastReplyTarget); }
                catch (SocketException) { }
                return;
            }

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

        private void SendWorldSnapshotToAllClients()
        {
            if (gameSocket == null || matchManager == null || !HasAnyRemoteClient()) return;
            hostTick++;

            writeStream.SetLength(0);
            writer.Write(PacketMagic);          // [0..3]
            writer.Write(PktWorldSnapshot);     // [4]
            writer.Write(hostTick);             // [5..8]
            const int EchoOffset = 9;
            writer.Write(0u);                   // [9..12] patched per client for exact per-client Ping!

            // Match State
            byte activeMask = ActiveSlotMask;
            writer.Write(activeMask);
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
            writer.Write((byte)Mathf.Clamp(matchManager.RedParkedRobotCount, 0, 2));
            writer.Write((byte)Mathf.Clamp(matchManager.MajorFoulCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.YellowCardCount, 0, 255));
            writer.Write(matchManager.IsOverloaded);
            writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(matchManager.NextFoulRemainingSeconds * 10f), 0, 255));

            // Blue Alliance Telemetry
            writer.Write((byte)Mathf.Clamp(matchManager.BlueHiveTipCount, 0, 255));
            writer.Write((ushort)Mathf.Clamp(matchManager.OpponentPenaltyPoints, 0, 65535));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueRaisedCellBallCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueGardenBallCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueParkedRobotCount, 0, 2));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueMajorFoulCount, 0, 255));
            writer.Write((byte)Mathf.Clamp(matchManager.BlueYellowCardCount, 0, 255));
            writer.Write(matchManager.IsBlueOverloaded);
            writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(matchManager.BlueNextFoulRemainingSeconds * 10f), 0, 255));

            // Active Robot Slots (only serialize occupied/active slots: 2 in 1v1, 4 in 2v2!)
            for (int s = 0; s < MaxSlots; s++)
            {
                if ((activeMask & (1 << s)) == 0) continue;
                var drv = matchManager.GetSlotDrive(s);
                var sht = matchManager.GetSlotShooter(s);
                writer.Write(PackRobotFlags(drv, sht));
                writer.Write((byte)(sht != null ? (int)sht.RobotVariant : 0));
                int rawHeld = Mathf.Clamp(sht != null ? sht.HeldPollenCount : 0, 0, 15);
                int rawCtrl = Mathf.Clamp(sht != null ? sht.TotalControlledCount : rawHeld, rawHeld, 15);
                writer.Write((byte)(rawHeld | (rawCtrl << 4)));
                WriteRobotTransform(drv, sht);
            }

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

            // Delta-compressed + rotating self-healing Ball Sync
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

            byte[] buf = writeStream.GetBuffer();
            int len = (int)writeStream.Length;

            // Unicast the same pre-serialized buffer to every connected client (1..3), patching only their 4-byte echo timestamp
            for (int s = 0; s < MaxSlots; s++)
            {
                if (!hostSlots[s].Occupied || hostSlots[s].IsHost || hostSlots[s].Peer == null) continue;
                uint echo = hostSlots[s].LastEchoClientTimeMs;
                buf[EchoOffset + 0] = (byte)(echo & 0xFF);
                buf[EchoOffset + 1] = (byte)((echo >> 8) & 0xFF);
                buf[EchoOffset + 2] = (byte)((echo >> 16) & 0xFF);
                buf[EchoOffset + 3] = (byte)((echo >> 24) & 0xFF);
                SendRawTo(buf, len, hostSlots[s].Peer);
            }
        }

        // =========================================================================
        // CLIENT LOOP (50 HZ + IMMEDIATE-EDGE INPUT + 60-144 FPS VISUAL REPLICA)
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

                if ((now - lastHostPacketTimeOnClient) > 6.5f)
                {
                    Disconnect(returnToMainMenu: false);
                    SetStatus("lan_st_timeout");
                    OnLanStateChanged?.Invoke();
                }
                return;
            }

            if ((now - lastHostPacketTimeOnClient) > PeerTimeoutSec)
            {
                Disconnect(returnToMainMenu: true);
                SetStatus("lan_st_host_lost");
                OnLanStateChanged?.Invoke();
                return;
            }

            bool inputLocked = matchManager == null ||
                               matchManager.CurrentPhase != BioBuzzMatchManager.MatchPhase.Playing ||
                               matchManager.IsLanPauseMenuOpen;
            float dz = matchManager?.LocalRobotDrive != null ? matchManager.LocalRobotDrive.StickDeadzone : 0.08f;
            RobotRemoteInputState.SampleLocalHardware(ref localClientInput, dz, inputLocked);

            byte flagHash = PackClientInputFlags(in localClientInput);
            byte edgeHash = (byte)(localClientInput.ToggleDriveSeq ^
                                   (localClientInput.ToggleAutoAimSeq << 1) ^
                                   (localClientInput.ResetDefaultHeadingSeq << 2) ^
                                   (localClientInput.ZeroHeadingSeq << 3) ^
                                   (localClientInput.ScoopToggleSeq << 4) ^
                                   (localClientInput.OuttakeTapSeq << 5) ^
                                   (localClientInput.RpmDownSeq << 6) ^
                                   (localClientInput.RpmUpSeq << 7));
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
                catch (IOException)
                {
                    continue;
                }
            }
        }

        private void HandleClientPacket(int dataLen, IPEndPoint sender)
        {
            if (dataLen < 5) return;
            if (clientHostPeer != null && !sender.Equals(clientHostPeer)) return;
            readStream.Position = 0;
            if (reader.ReadUInt32() != PacketMagic) return;
            byte pktType = reader.ReadByte();

            if (pktType == PktWelcome)
            {
                if (dataLen < 10) return;
                byte ver = reader.ReadByte();
                if (ver != ProtocolVersion) return;
                HostTimedPk = reader.ReadBoolean();
                int assignedSlot = reader.ReadByte();
                byte activeMask = reader.ReadByte();
                string hostName = readStream.Position < dataLen ? reader.ReadString() : sender.Address.ToString();

                lastHostPacketTimeOnClient = Time.unscaledTime;
                LocalSlotIndex = Mathf.Clamp(assignedSlot, 0, MaxSlots - 1);
                ConnectedPeerLabel = $"{hostName} ({sender.Address})";

                bool wasConnecting = CurrentState == LanState.Connecting;
                if (wasConnecting)
                {
                    CurrentState = LanState.ClientLobby;
                    matchManager?.PlayUiConfirm();
                }

                matchManager?.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.ClientBlue, HostTimedPk, LocalSlotIndex, activeMask);
                SetStatus("lan_st_connected_wait", ConnectedPeerLabel);
                OnLanStateChanged?.Invoke();
            }
            else if (pktType == PktLobbyRoster)
            {
                if (dataLen < 10) return;
                lastHostPacketTimeOnClient = Time.unscaledTime;
                HostTimedPk = reader.ReadBoolean();
                byte activeMask = reader.ReadByte();
                int yourSlot = Mathf.Clamp(reader.ReadByte(), 0, MaxSlots - 1);
                bool changed = false;
                if (yourSlot != LocalSlotIndex)
                {
                    LocalSlotIndex = yourSlot;
                    changed = true;
                }

                for (int s = 0; s < MaxSlots; s++)
                {
                    if (readStream.Position >= dataLen) return;
                    var info = new SlotRosterInfo
                    {
                        Occupied = reader.ReadBoolean(),
                        IsHost = reader.ReadBoolean(),
                        PingMs = reader.ReadUInt16(),
                        PlayerName = reader.ReadString(),
                        Variant = (VespaRobotVariant)Mathf.Clamp(reader.ReadByte(), 0, BioBuzzMatchManager.RobotVariantCount - 1)
                    };
                    if (syncedRoster[s].Occupied != info.Occupied ||
                        syncedRoster[s].IsHost != info.IsHost ||
                        syncedRoster[s].PlayerName != info.PlayerName ||
                        syncedRoster[s].Variant != info.Variant)
                    {
                        changed = true;
                    }
                    syncedRoster[s] = info;
                }

                if (matchManager != null && (matchManager.ActiveSlotMask != activeMask || matchManager.LocalSlotIndex != LocalSlotIndex))
                {
                    matchManager.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.ClientBlue, HostTimedPk, LocalSlotIndex, activeMask);
                    changed = true;
                }

                if (changed) OnLanStateChanged?.Invoke();
            }
            else if (pktType == PktWorldSnapshot)
            {
                if (dataLen < 47) return;
                lastHostPacketTimeOnClient = Time.unscaledTime;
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

                byte activeMask = reader.ReadByte();
                var mode = (BioBuzzMatchManager.GameMode)reader.ReadByte();
                var phase = (BioBuzzMatchManager.MatchPhase)reader.ReadByte();
                float clockSec = reader.ReadSingle();
                float countdownSec = reader.ReadSingle();
                var outcome = (BioBuzzMatchManager.MatchOutcome)reader.ReadByte();

                int redTips = reader.ReadByte();
                int redPenaltyBonus = reader.ReadUInt16();
                int redRaised = reader.ReadByte();
                int redGarden = reader.ReadByte();
                int redParkedCount = reader.ReadByte();
                int redFouls = reader.ReadByte();
                int redCards = reader.ReadByte();
                bool redOver = reader.ReadBoolean();
                float redNextFoul = reader.ReadByte() / 10f;

                int blueTips = reader.ReadByte();
                int bluePenaltyFromRed = reader.ReadUInt16();
                int blueRaised = reader.ReadByte();
                int blueGarden = reader.ReadByte();
                int blueParkedCount = reader.ReadByte();
                int blueFouls = reader.ReadByte();
                int blueCards = reader.ReadByte();
                bool blueOver = reader.ReadBoolean();
                float blueNextFoul = reader.ReadByte() / 10f;

                if (isNewer && matchManager != null && matchManager.ActiveSlotMask != activeMask)
                {
                    if (CurrentState == LanState.ClientInMatch)
                    {
                        matchManager.ApplyMidMatchActiveSlotMask(activeMask);
                    }
                    else
                    {
                        matchManager.ConfigureLanSession(BioBuzzMatchManager.LanSessionRole.ClientBlue, mode == BioBuzzMatchManager.GameMode.LanPkTimed, LocalSlotIndex, activeMask);
                    }
                }

                bool snap = clientNeedsFirstSnap;
                for (int s = 0; s < MaxSlots; s++)
                {
                    if ((activeMask & (1 << s)) == 0) continue;
                    if (readStream.Position + 21 > dataLen) return;
                    byte flags = reader.ReadByte();
                    byte rawVar = reader.ReadByte();
                    byte packedCtrl = reader.ReadByte();
                    int held = packedCtrl & 0x0F;
                    int totalCtrl = Mathf.Max(held, (packedCtrl >> 4) & 0x0F);
                    ReadRobotTransform(reader, out Vector3 pos, out float yaw, out Vector3 vel, out float yawRate, out float turret, out float scoopDeg, out float intakePwr, out float targetRpm, out float hoodElev);

                    if (isNewer && matchManager != null)
                    {
                        UnpackRobotFlags(flags, out bool full, out bool aim, out bool fc, out bool scoopDep, out bool slow, out bool deadZone, out bool nectarJammed, out bool chassisAimed);
                        VespaRobotVariant netVar = rawVar < BioBuzzMatchManager.RobotVariantCount ? (VespaRobotVariant)rawVar : VespaRobotVariant.VespaGen1;
                        matchManager.EnsureSlotRobotVariant(s, netVar);
                        if (s == LocalSlotIndex)
                        {
                            BioBuzzKeybinds.ActiveRobotVariant = netVar;
                        }
                        matchManager.GetSlotDrive(s)?.ApplyNetworkPose(pos, yaw, vel, yawRate, fc, slow, snap);
                        matchManager.GetSlotShooter(s)?.ApplyNetworkVisualState(turret, scoopDeg, intakePwr, held, full, aim, scoopDep, deadZone, targetRpm, nectarJammed, hoodElev, chassisAimed, snap, totalCtrl);
                    }
                }

                if (readStream.Position + 10 > dataLen) return;
                float redHiveTilt = reader.ReadSingle();
                float blueHiveTilt = reader.ReadSingle();

                int ringCount = Mathf.Min(reader.ReadByte(), EventRingCapacity);
                scratchPendingEvents.Clear();
                for (int i = 0; i < ringCount; i++)
                {
                    if (readStream.Position + 8 > dataLen) return;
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

                if (readStream.Position + 1 > dataLen) return;
                int dirtyBallCount = Mathf.Min(reader.ReadByte(), MaxTrackedBalls);
                if (isNewer)
                {
                    for (int k = 0; k < dirtyBallCount; k++)
                    {
                        if (readStream.Position + 10 > dataLen) break;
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

                    matchManager?.RedHive?.ApplyNetworkState(redHiveTilt, redTips, redRaised, snap);
                    matchManager?.BlueHive?.ApplyNetworkState(blueHiveTilt, blueTips, blueRaised, snap);

                    LanState desiredState = (phase == BioBuzzMatchManager.MatchPhase.MainMenu || phase == BioBuzzMatchManager.MatchPhase.MatchSetup)
                        ? LanState.ClientLobby
                        : LanState.ClientInMatch;
                    if (desiredState != CurrentState)
                    {
                        CurrentState = desiredState;
                        localClientInput = default;
                        if (desiredState == LanState.ClientInMatch) SetStatus("lan_st_pk_live");
                        else SetStatus("lan_st_connected_wait", ConnectedPeerLabel);
                        OnLanStateChanged?.Invoke();
                    }

                    matchManager?.ApplyClientNetworkMatchState(
                        mode, phase, clockSec, countdownSec, outcome,
                        redTips, redPenaltyBonus, redRaised, redGarden, redParkedCount, redFouls, redCards, redOver, redNextFoul,
                        blueTips, bluePenaltyFromRed, blueRaised, blueGarden, blueParkedCount, blueFouls, blueCards, blueOver, blueNextFoul);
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

            int slotIdx = ev.Arg1;
            BioBuzzAudioManager audio = matchManager?.AudioManager;
            if (audio == null) return;

            if (slotIdx == LocalSlotIndex)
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
            if (gameSocket == null || clientHostPeer == null) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktHello);
            writer.Write(ProtocolVersion);
            writer.Write(GetLocalPlayerName());
            writer.Write((byte)(matchManager != null ? matchManager.SelectedRobotVariant : VespaRobotVariant.VespaGen1));
            SendBufferTo(clientHostPeer);
        }

        private void SendSelectSlotToHost(byte desiredSlot)
        {
            if (gameSocket == null || clientHostPeer == null) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktSelectSlot);
            writer.Write(desiredSlot);
            SendBufferTo(clientHostPeer);
        }

        private void SendSelectVariantToHost(byte variant)
        {
            if (gameSocket == null || clientHostPeer == null) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktSelectVariant);
            writer.Write(variant);
            SendBufferTo(clientHostPeer);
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
            if (inp.AutoFaceHeld) flags |= 1 << 7;
            return flags;
        }

        private void SendClientInputToHost()
        {
            if (gameSocket == null || clientHostPeer == null) return;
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
            writer.Write(localClientInput.RpmDownSeq);
            writer.Write(localClientInput.RpmUpSeq);

            SendBufferTo(clientHostPeer);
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
                    using (var br = new BinaryReader(ms, Encoding.UTF8))
                    {
                        if (br.ReadUInt32() != PacketMagic) continue;
                        byte pktType = br.ReadByte();
                        byte ver = br.ReadByte();
                        if (ver != ProtocolVersion) continue;

                        if (pktType == PktDiscoveryQuery)
                        {
                            if (data.Length >= 10 && IsHosting && CurrentState != LanState.HostingInMatch)
                            {
                                uint queryMs = br.ReadUInt32();
                                SendDiscoveryBeacon(unicastReplyTarget: sender, echoQueryMs: queryMs);
                            }
                            continue;
                        }

                        if (pktType != PktDiscoveryBeacon || data.Length < 17) continue;
                        if (IsHosting) continue;

                        int gamePort = br.ReadUInt16();
                        bool timedPk = br.ReadBoolean();
                        bool inMatch = br.ReadBoolean();
                        int playerCount = br.ReadByte();
                        int maxPlayers = br.ReadByte();
                        uint echoQueryMs = br.ReadUInt32();
                        string hostName = br.ReadString();
                        string ip = sender.Address.ToString();

                        int measuredPing = -1;
                        uint nowMs = (uint)(Time.unscaledTimeAsDouble * 1000.0);
                        if (echoQueryMs > 0 && nowMs >= echoQueryMs && (nowMs - echoQueryMs) < 3000)
                        {
                            measuredPing = (int)(nowMs - echoQueryMs);
                        }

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
                            MaxPlayers = Mathf.Max(2, maxPlayers),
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
            if (matchManager == null) return;
            if (!eventsSubscribed)
            {
                eventsSubscribed = true;
                matchManager.OnArenaNetworkEvent += PushHostArenaEvent;
                matchManager.OnPhaseChanged += HandleHostPhaseChanged;
            }
            // Re-attach cleanly to all 4 slot shooters (including runtime-cloned Red2 & Blue2)
            for (int s = 0; s < MaxSlots; s++)
            {
                var sht = matchManager.GetSlotShooter(s);
                if (sht != null)
                {
                    sht.OnMechanismEvent -= PushHostMechEvent;
                    sht.OnMechanismEvent += PushHostMechEvent;
                }
            }
        }

        private void UnsubscribeHostEvents()
        {
            if (!eventsSubscribed || matchManager == null) return;
            eventsSubscribed = false;
            matchManager.OnArenaNetworkEvent -= PushHostArenaEvent;
            matchManager.OnPhaseChanged -= HandleHostPhaseChanged;
            for (int s = 0; s < MaxSlots; s++)
            {
                var sht = matchManager.GetSlotShooter(s);
                if (sht != null) sht.OnMechanismEvent -= PushHostMechEvent;
            }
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

        private void PushHostMechEvent(int slotIndex, byte mechEvt, byte arg)
        {
            if (!IsHosting) return;
            PushEventRing(EvtScopeMech, mechEvt, (byte)Mathf.Clamp(slotIndex, 0, MaxSlots - 1), arg);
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
            if (gameSocket == null) return;
            writeStream.SetLength(0);
            writer.Write(PacketMagic);
            writer.Write(PktDisconnect);
            byte[] buf = writeStream.GetBuffer();
            int len = (int)writeStream.Length;

            if (IsHosting)
            {
                for (int s = 0; s < MaxSlots; s++)
                {
                    if (hostSlots[s].Occupied && !hostSlots[s].IsHost && hostSlots[s].Peer != null)
                    {
                        SendRawTo(buf, len, hostSlots[s].Peer);
                    }
                }
            }
            else if (clientHostPeer != null)
            {
                SendRawTo(buf, len, clientHostPeer);
            }
        }

        private void SendBufferTo(IPEndPoint target)
        {
            if (gameSocket == null || target == null) return;
            SendRawTo(writeStream.GetBuffer(), (int)writeStream.Length, target);
        }

        private void SendRawTo(byte[] buf, int len, IPEndPoint target)
        {
            if (gameSocket == null || target == null) return;
            try
            {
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

        private static byte PackRobotFlags(VespaDrivetrainController drive, VespaTurretAndShooter shooter)
        {
            byte f = 0;
            if (shooter != null && shooter.IsConfirmedBallsFull) f |= 1 << 0;
            if (shooter != null && shooter.IsAutoAimEnabled) f |= 1 << 1;
            if (drive != null && drive.IsFieldCentric) f |= 1 << 2;
            if (shooter != null && shooter.IsScoopDeployed) f |= 1 << 3;
            if (drive != null && drive.IsSlowMode) f |= 1 << 4;
            if (shooter != null && shooter.IsTargetInTurretDeadZone) f |= 1 << 5;
            if (shooter != null && shooter.IsNectarJammedInIntake) f |= 1 << 6;
            if (shooter != null && shooter.IsChassisAimedAtTarget) f |= 1 << 7;
            return f;
        }

        private static void UnpackRobotFlags(byte f, out bool full, out bool aim, out bool fieldCentric, out bool scoopDep, out bool slow, out bool deadZone, out bool nectarJammed, out bool chassisAimed)
        {
            full = (f & (1 << 0)) != 0;
            aim = (f & (1 << 1)) != 0;
            fieldCentric = (f & (1 << 2)) != 0;
            scoopDep = (f & (1 << 3)) != 0;
            slow = (f & (1 << 4)) != 0;
            deadZone = (f & (1 << 5)) != 0;
            nectarJammed = (f & (1 << 6)) != 0;
            chassisAimed = (f & (1 << 7)) != 0;
        }

        private void WriteRobotTransform(VespaDrivetrainController drive, VespaTurretAndShooter shooter)
        {
            Vector3 p = drive != null ? drive.transform.position : Vector3.zero;
            float yaw = drive != null ? drive.transform.eulerAngles.y : 0f;
            Vector3 vel = drive != null ? drive.HorizontalVelocity : Vector3.zero;
            float yawRate = drive != null ? drive.YawRateRad : 0f;
            float turret = shooter != null ? shooter.CurrentTurretYawDeg : 180f;
            float scoop = shooter != null ? shooter.CurrentScoopAngleDeg : 0f;
            float intakePwr = shooter != null ? shooter.CurrentIntakePower : 0f;
            float targetRpm = shooter != null ? shooter.TargetShooterRpm : 4200f;
            float hoodElev = shooter != null ? shooter.CurrentHoodElevationDeg : 73f;

            writer.Write(p.x);
            writer.Write(p.z);
            writer.Write(yaw);
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(vel.x * 1000f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(vel.z * 1000f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(yawRate * 1000f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(turret * 10f), -32000, 32000));
            writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(scoop * 100f), -32000, 32000));
            writer.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(intakePwr * 100f), -127, 127));
            writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(targetRpm / 50f), 0, 255));
            writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt(hoodElev), 0, 90));
        }

        private static void ReadRobotTransform(
            BinaryReader br,
            out Vector3 pos,
            out float yaw,
            out Vector3 vel,
            out float yawRate,
            out float turretYaw,
            out float scoopDeg,
            out float intakePower,
            out float targetRpm,
            out float hoodElevDeg)
        {
            float px = br.ReadSingle();
            float pz = br.ReadSingle();
            pos = new Vector3(px, 0.002f, pz);
            yaw = br.ReadSingle();
            vel = new Vector3(br.ReadInt16() / 1000f, 0f, br.ReadInt16() / 1000f);
            yawRate = br.ReadInt16() / 1000f;
            turretYaw = br.ReadInt16() / 10f;
            scoopDeg = br.ReadInt16() / 100f;
            intakePower = br.ReadSByte() / 100f;
            targetRpm = br.ReadByte() * 50f;
            hoodElevDeg = br.ReadByte();
        }

        private static string GetLocalPlayerName()
        {
            string n = Environment.MachineName;
            if (string.IsNullOrWhiteSpace(n)) return "Player";
            return n.Length > 18 ? n.Substring(0, 18) : n;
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

            if (lanIps.Count > 0) return lanIps[0];
            if (otherIps.Count > 0) return otherIps[0];
            return "127.0.0.1";
        }
    }
}
