using System.Collections.Generic;
using UnityEngine;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Audio
{
    /// <summary>
    /// Synthesizes and manages all studio-balanced 44.1 kHz procedural audio for BioBuzzSim:
    /// - UI & menu tactile clicks / confirm / back / toggles
    /// - Official FIRST FTC Arena cues (3-2-1 countdown, TeleOp start horn, Hive tip +20 chime,
    ///   30s Endgame alert, 0:00 match-end buzzer, G407 overload alarm & referee pea-whistle)
    /// - Team 19705 VESPA robot mechanisms (speed-modulated Mecanum drive loop, power-modulated
    ///   silicone roller intake loop, flywheel Pollen launch, pitch-stepped Pollen pickup,
    ///   KIRIN green 4/4 full-lock chime, Nectar upper-chute pass, Flower Scoop servo whirr)
    /// - Subtle velocity-scaled hollow plastic Pollen / Nectar collision clacks.
    /// </summary>
    public class BioBuzzAudioManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const string MasterVolumePrefsKey = "BioBuzzSim_MasterVolume";
        private const float DefaultMasterVolume = 0.80f;

        private const int MechVoiceCount = 4;
        private const int ImpactVoiceCount = 2;

        private AudioSource uiSource;
        private AudioSource arenaSource;
        private AudioSource[] mechVoices;
        private AudioSource[] impactVoices;
        private int nextMechVoiceIdx;
        private int nextImpactVoiceIdx;
        private AudioSource driveLoopSource;
        private AudioSource intakeLoopSource;

        private AudioClip clipUiClick;
        private AudioClip clipUiConfirm;
        private AudioClip clipUiBack;
        private AudioClip clipToggleOn;
        private AudioClip clipToggleOff;

        private AudioClip clipCountdownBeep;
        private AudioClip clipMatchStart;
        private AudioClip clipEndgameWarning;
        private AudioClip clipMatchEnd;
        private AudioClip clipHiveTip;
        private AudioClip clipRefereeAlarm;
        private AudioClip clipRefereeWhistle;

        private AudioClip clipPollenPickup;
        private AudioClip clipHopperFullLock;
        private AudioClip clipPollenLaunch;
        private AudioClip clipPollenSpit;
        private AudioClip clipNectarPass;
        private AudioClip clipScoopDown;
        private AudioClip clipScoopUp;
        private AudioClip clipImpactPollen;
        private AudioClip clipImpactNectar;

        private AudioClip clipDriveLoop;
        private AudioClip clipIntakeLoop;

        private VespaDrivetrainController robotDrive;
        private VespaTurretAndShooter robotShooter;

        private float masterVolume = DefaultMasterVolume;
        private float smoothedDriveIntensity;
        private float smoothedIntakeMag;
        private float nextAllowedImpactTime;
        private float impactSuppressionUntil;

        public float MasterVolume => masterVolume;
        public int LoadedClipCount { get; private set; }
        public bool IsDriveLoopAudible => driveLoopSource != null && driveLoopSource.isPlaying && driveLoopSource.volume > 0.005f;
        public bool IsIntakeLoopAudible => intakeLoopSource != null && intakeLoopSource.isPlaying && intakeLoopSource.volume > 0.005f;

        private void Awake()
        {
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePrefsKey, DefaultMasterVolume));
            EnsureAudioListener();
            CreateAudioSources();
            GenerateAllClips();
            ApplyMasterVolume();
            impactSuppressionUntil = Time.time + 1.0f;
        }

        private void Start()
        {
            ResolveRobotReferences();
            AttachBallImpactRelays();
            StartMechanismLoops();
        }

        private void Update()
        {
            if (robotDrive == null || robotShooter == null)
            {
                ResolveRobotReferences();
            }

            UpdateDrivetrainLoopAudio(Time.unscaledDeltaTime);
            UpdateIntakeLoopAudio(Time.unscaledDeltaTime);
        }

        public void SetMasterVolume(float volume01, bool save = true)
        {
            masterVolume = Mathf.Clamp01(volume01);
            ApplyMasterVolume();
            if (save)
            {
                PlayerPrefs.SetFloat(MasterVolumePrefsKey, masterVolume);
                PlayerPrefs.Save();
            }
        }

        public void SetAudioFollowRobot(VespaDrivetrainController drive, VespaTurretAndShooter shooter)
        {
            if (drive != null) robotDrive = drive;
            if (shooter != null) robotShooter = shooter;
        }

        public void SuppressBallImpactsBriefly(float seconds = 0.65f)
        {
            impactSuppressionUntil = Mathf.Max(impactSuppressionUntil, Time.time + seconds);
        }

        private void ApplyMasterVolume()
        {
            AudioListener.volume = masterVolume;
        }

        private void EnsureAudioListener()
        {
            if (FindAnyObjectByType<AudioListener>() == null)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    cam.gameObject.AddComponent<AudioListener>();
                }
                else
                {
                    gameObject.AddComponent<AudioListener>();
                }
            }
        }

        private void CreateAudioSources()
        {
            uiSource = CreateChannelSource("UI_SFX", loop: false, baseVolume: 0.42f);
            arenaSource = CreateChannelSource("Arena_SFX", loop: false, baseVolume: 0.56f);
            mechVoices = new AudioSource[MechVoiceCount];
            for (int i = 0; i < MechVoiceCount; i++)
            {
                mechVoices[i] = CreateChannelSource($"Robot_Mech_Voice{i}", loop: false, baseVolume: 0.52f);
            }
            impactVoices = new AudioSource[ImpactVoiceCount];
            for (int i = 0; i < ImpactVoiceCount; i++)
            {
                impactVoices[i] = CreateChannelSource($"Ball_Impact_Voice{i}", loop: false, baseVolume: 0.48f);
            }
            driveLoopSource = CreateChannelSource("Robot_Drive_Loop", loop: true, baseVolume: 0f);
            intakeLoopSource = CreateChannelSource("Robot_Intake_Loop", loop: true, baseVolume: 0f);
        }

        private AudioSource CreateChannelSource(string childName, bool loop, float baseVolume)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = baseVolume;
            src.ignoreListenerPause = !loop;
            return src;
        }

        private void ResolveRobotReferences()
        {
            if (robotDrive == null) robotDrive = FindAnyObjectByType<VespaDrivetrainController>();
            if (robotShooter == null) robotShooter = FindAnyObjectByType<VespaTurretAndShooter>();
        }

        private void AttachBallImpactRelays()
        {
            Rigidbody[] allBodies = FindObjectsByType<Rigidbody>();
            for (int i = 0; i < allBodies.Length; i++)
            {
                Rigidbody rb = allBodies[i];
                if (rb == null) continue;
                string n = rb.gameObject.name;
                bool isPollen = n.StartsWith("Pollen_");
                bool isNectar = n.StartsWith("Nectar_");
                if (!isPollen && !isNectar) continue;

                BioBuzzBallImpactRelay relay = rb.GetComponent<BioBuzzBallImpactRelay>();
                if (relay == null)
                {
                    relay = rb.gameObject.AddComponent<BioBuzzBallImpactRelay>();
                }
                relay.Configure(this, isNectar);
            }
        }

        private void StartMechanismLoops()
        {
            if (driveLoopSource != null && clipDriveLoop != null)
            {
                driveLoopSource.clip = clipDriveLoop;
                driveLoopSource.volume = 0f;
                driveLoopSource.Play();
            }

            if (intakeLoopSource != null && clipIntakeLoop != null)
            {
                intakeLoopSource.clip = clipIntakeLoop;
                intakeLoopSource.volume = 0f;
                intakeLoopSource.Play();
            }
        }

        private void UpdateDrivetrainLoopAudio(float dt)
        {
            if (driveLoopSource == null || !driveLoopSource.isPlaying) return;

            float targetIntensity = 0f;
            if (robotDrive != null && !robotDrive.InputLocked)
            {
                float speedNorm = Mathf.Clamp01(robotDrive.HorizontalVelocity.magnitude / 2.34f);
                float yawNorm = Mathf.Clamp01(Mathf.Abs(robotDrive.YawRateRad) / 7.24f);
                targetIntensity = Mathf.Clamp01(Mathf.Max(speedNorm, yawNorm * 0.78f));
                if (targetIntensity < 0.04f) targetIntensity = 0f;
            }

            float lerpRate = targetIntensity > smoothedDriveIntensity ? 11f : 14f;
            smoothedDriveIntensity = Mathf.MoveTowards(smoothedDriveIntensity, targetIntensity, lerpRate * dt);

            driveLoopSource.volume = smoothedDriveIntensity * 0.17f;
            driveLoopSource.pitch = Mathf.Lerp(0.72f, 1.48f, smoothedDriveIntensity);
        }

        private void UpdateIntakeLoopAudio(float dt)
        {
            if (intakeLoopSource == null || !intakeLoopSource.isPlaying) return;

            float rawPower = 0f;
            if (robotShooter != null && !robotShooter.InputLocked)
            {
                rawPower = robotShooter.CurrentIntakePower;
            }

            float targetMag = Mathf.Abs(rawPower);
            smoothedIntakeMag = Mathf.MoveTowards(smoothedIntakeMag, targetMag, 14f * dt);

            intakeLoopSource.volume = smoothedIntakeMag * 0.14f;
            float basePitch = rawPower < -0.05f ? 0.76f : 1.0f;
            intakeLoopSource.pitch = basePitch + smoothedIntakeMag * 0.36f;
        }

        // =====================================================================
        // PUBLIC PLAYBACK API
        // =====================================================================

        public void PlayUiClick(AudioClip overrideClip = null)
        {
            PlayOneShotClean(uiSource, overrideClip != null ? overrideClip : clipUiClick, 0.55f, 1.0f);
        }

        public void PlayUiConfirm()
        {
            PlayOneShotClean(uiSource, clipUiConfirm, 0.65f, 1.0f);
        }

        public void PlayUiBack()
        {
            PlayOneShotClean(uiSource, clipUiBack, 0.52f, 1.0f);
        }

        public void PlayToggle(bool enabled)
        {
            PlayOneShotClean(uiSource, enabled ? clipToggleOn : clipToggleOff, 0.58f, 1.0f);
        }

        public void PlayCountdownBeep(AudioClip overrideClip = null)
        {
            PlayOneShotClean(arenaSource, overrideClip != null ? overrideClip : clipCountdownBeep, 0.78f, 1.0f);
        }

        public void PlayMatchStart(AudioClip overrideClip = null)
        {
            PlayOneShotClean(arenaSource, overrideClip != null ? overrideClip : clipMatchStart, 0.85f, 1.0f);
        }

        public void PlayEndgameWarning(AudioClip overrideClip = null)
        {
            PlayOneShotClean(arenaSource, overrideClip != null ? overrideClip : clipEndgameWarning, 0.82f, 1.0f);
        }

        public void PlayMatchEnd(AudioClip overrideClip = null)
        {
            PlayOneShotClean(arenaSource, overrideClip != null ? overrideClip : clipMatchEnd, 0.85f, 1.0f);
        }

        public void PlayHiveTip(AudioClip overrideClip = null)
        {
            PlayOneShotClean(arenaSource, overrideClip != null ? overrideClip : clipHiveTip, 0.90f, 1.0f);
        }

        public void PlayRefereeAlarm()
        {
            PlayOneShotClean(arenaSource, clipRefereeAlarm, 0.75f, 1.0f);
        }

        public void PlayRefereeWhistle()
        {
            PlayOneShotClean(arenaSource, clipRefereeWhistle, 0.82f, 1.0f);
        }

        public void PlayPollenPickup(int heldCount)
        {
            float pitch = 0.92f + Mathf.Clamp(heldCount, 1, 6) * 0.065f;
            PlayPooledOneShot(mechVoices, ref nextMechVoiceIdx, clipPollenPickup, 0.72f, pitch);
        }

        public void PlayHopperFullLock()
        {
            PlayPooledOneShot(mechVoices, ref nextMechVoiceIdx, clipHopperFullLock, 0.68f, 1.0f);
        }

        public void PlayPollenLaunch()
        {
            float jitter = Random.Range(0.96f, 1.05f);
            PlayPooledOneShot(mechVoices, ref nextMechVoiceIdx, clipPollenLaunch, 0.88f, jitter);
        }

        public void PlayPollenSpit(bool gentleAutoReject = false)
        {
            float vol = gentleAutoReject ? 0.52f : 0.72f;
            float pitch = gentleAutoReject ? 0.88f : Random.Range(0.96f, 1.04f);
            PlayPooledOneShot(mechVoices, ref nextMechVoiceIdx, clipPollenSpit, vol, pitch);
        }

        public void PlayNectarPass()
        {
            PlayPooledOneShot(mechVoices, ref nextMechVoiceIdx, clipNectarPass, 0.68f, Random.Range(0.96f, 1.04f));
        }

        public void PlayScoopServo(bool deployingDown)
        {
            PlayPooledOneShot(mechVoices, ref nextMechVoiceIdx, deployingDown ? clipScoopDown : clipScoopUp, 0.45f, 1.0f);
        }

        internal void NotifyBallImpact(bool isNectar, float impactSpeed)
        {
            if (Time.time < impactSuppressionUntil || Time.time < nextAllowedImpactTime) return;
            if (impactSpeed < 1.15f) return;

            nextAllowedImpactTime = Time.time + 0.045f;
            float norm = Mathf.Clamp01((impactSpeed - 1.0f) / 4.2f);
            float vol = Mathf.Lerp(0.10f, 0.36f, norm);
            float pitch = Random.Range(0.92f, 1.09f);
            PlayPooledOneShot(impactVoices, ref nextImpactVoiceIdx, isNectar ? clipImpactNectar : clipImpactPollen, vol, pitch);
        }

        private static void PlayPooledOneShot(AudioSource[] pool, ref int cursor, AudioClip clip, float volumeScale, float pitch)
        {
            if (pool == null || pool.Length == 0 || clip == null) return;
            AudioSource src = pool[cursor % pool.Length];
            cursor = (cursor + 1) % pool.Length;
            if (src == null) return;
            src.pitch = pitch;
            src.PlayOneShot(clip, volumeScale);
        }

        private void PlayOneShotClean(AudioSource src, AudioClip clip, float volumeScale, float pitch)
        {
            if (src == null || clip == null) return;
            src.pitch = pitch;
            src.PlayOneShot(clip, volumeScale);
        }

        // =====================================================================
        // PROCEDURAL 44.1 kHz DSP AUDIO SYNTHESIS
        // =====================================================================

        private void GenerateAllClips()
        {
            clipUiClick = SynthUiClick();
            clipUiConfirm = SynthTwoNoteChime("SFX_UiConfirm", 1046.5f, 1318.5f, 0.042f, 0.055f, 0.32f);
            clipUiBack = SynthTwoNoteChime("SFX_UiBack", 659.25f, 493.88f, 0.032f, 0.042f, 0.26f);
            clipToggleOn = SynthTwoNoteChime("SFX_ToggleOn", 880f, 1174.66f, 0.028f, 0.036f, 0.28f);
            clipToggleOff = SynthTwoNoteChime("SFX_ToggleOff", 739.99f, 523.25f, 0.028f, 0.036f, 0.26f);

            clipCountdownBeep = SynthCountdownBeep();
            clipMatchStart = SynthMatchStartHorn();
            clipEndgameWarning = SynthEndgameAlert();
            clipMatchEnd = SynthMatchEndBuzzer();
            clipHiveTip = SynthHiveTipScore();
            clipRefereeAlarm = SynthRefereeAlarm();
            clipRefereeWhistle = SynthRefereeWhistle();

            clipPollenPickup = SynthPollenPickup();
            clipHopperFullLock = SynthTwoNoteChime("SFX_HopperFullLock", 880f, 1318.5f, 0.055f, 0.095f, 0.34f);
            clipPollenLaunch = SynthPollenLaunch();
            clipPollenSpit = SynthPollenSpit();
            clipNectarPass = SynthNectarPass();
            clipScoopDown = SynthServoWhirr("SFX_ScoopDown", 560f, 390f, 0.16f);
            clipScoopUp = SynthServoWhirr("SFX_ScoopUp", 410f, 610f, 0.16f);
            clipImpactPollen = SynthBallImpact("SFX_ImpactPollen", 1180f, 2320f, 0.052f, 101);
            clipImpactNectar = SynthBallImpact("SFX_ImpactNectar", 740f, 1490f, 0.068f, 202);

            clipDriveLoop = SynthDriveLoop();
            clipIntakeLoop = SynthIntakeLoop();

            LoadedClipCount = 23;
        }

        private void OnDestroy()
        {
            AudioClip[] clips =
            {
                clipUiClick, clipUiConfirm, clipUiBack, clipToggleOn, clipToggleOff,
                clipCountdownBeep, clipMatchStart, clipEndgameWarning,
                clipMatchEnd, clipHiveTip, clipRefereeAlarm, clipRefereeWhistle,
                clipPollenPickup, clipHopperFullLock, clipPollenLaunch, clipPollenSpit, clipNectarPass,
                clipScoopDown, clipScoopUp, clipImpactPollen, clipImpactNectar,
                clipDriveLoop, clipIntakeLoop
            };
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) Destroy(clips[i]);
            }
        }

        private static AudioClip CreateClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthUiClick()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.032f);
            float[] data = new float[n];
            var rng = new System.Random(11);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)n;
                float freq = Mathf.Lerp(1120f, 660f, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.28f * (noise - lp);
                float env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t * 145f);
                data[i] = (0.72f * Mathf.Sin(phase) + 0.28f * lp) * env * 0.42f;
            }
            return CreateClip("SFX_UiClick", data);
        }

        private static AudioClip SynthTwoNoteChime(string name, float f1, float f2, float d1, float d2, float gain)
        {
            int n1 = Mathf.RoundToInt(SampleRate * d1);
            int n2 = Mathf.RoundToInt(SampleRate * d2);
            float[] data = new float[n1 + n2];
            for (int i = 0; i < data.Length; i++)
            {
                bool first = i < n1;
                float f = first ? f1 : f2;
                float localT = (first ? i : (i - n1)) / (float)SampleRate;
                float dur = first ? d1 : d2;
                float atk = Mathf.Min(1f, localT / 0.004f);
                float rel = Mathf.Exp(-localT * (4.2f / dur));
                float w = 0.80f * Mathf.Sin(2f * Mathf.PI * f * localT) +
                          0.20f * Mathf.Sin(2f * Mathf.PI * f * 2f * localT);
                data[i] = w * atk * rel * gain;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthCountdownBeep()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.135f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float atk = Mathf.Min(1f, t / 0.005f);
                float rel = t > 0.085f ? Mathf.Clamp01((0.135f - t) / 0.050f) : 1f;
                float w = 0.78f * Mathf.Sin(2f * Mathf.PI * 880f * t) +
                          0.16f * Mathf.Sin(2f * Mathf.PI * 1760f * t) +
                          0.06f * Mathf.Sin(2f * Mathf.PI * 2640f * t);
                data[i] = w * atk * rel * 0.48f;
            }
            return CreateClip("SFX_CountdownBeep", data);
        }

        private static AudioClip SynthMatchStartHorn()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.48f);
            float[] data = new float[n];
            float[] chord = { 523.25f, 659.25f, 783.99f, 1046.50f };
            float[] weights = { 0.34f, 0.24f, 0.24f, 0.18f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float atk = Mathf.Min(1f, t / 0.012f);
                float rel = t > 0.24f ? Mathf.Exp(-(t - 0.24f) * 9.5f) : 1f;
                float sum = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    float f = chord[c];
                    sum += weights[c] * (0.82f * Mathf.Sin(2f * Mathf.PI * f * t) +
                                         0.18f * Mathf.Sin(2f * Mathf.PI * f * 2f * t));
                }
                data[i] = sum * atk * rel * 0.56f;
            }
            return CreateClip("SFX_MatchStart", data);
        }

        private static AudioClip SynthEndgameAlert()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.66f);
            float[] data = new float[n];
            float[] freqs = { 587.33f, 739.99f, 880.00f };
            float pulseDur = 0.22f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                int idx = Mathf.Clamp((int)(t / pulseDur), 0, 2);
                float lt = t - idx * pulseDur;
                float atk = Mathf.Min(1f, lt / 0.008f);
                float rel = lt > 0.13f ? Mathf.Clamp01((pulseDur - lt) / 0.09f) : 1f;
                float f = freqs[idx];
                float w = 0.72f * Mathf.Sin(2f * Mathf.PI * f * lt) +
                          0.20f * Mathf.Sin(2f * Mathf.PI * f * 2f * lt) +
                          0.08f * Mathf.Sin(2f * Mathf.PI * f * 3f * lt);
                data[i] = w * atk * rel * 0.50f;
            }
            return CreateClip("SFX_EndgameWarning", data);
        }

        private static AudioClip SynthMatchEndBuzzer()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.88f);
            float[] data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float atk = Mathf.Min(1f, t / 0.015f);
                float rel = t > 0.62f ? Mathf.Clamp01((0.88f - t) / 0.26f) : 1f;
                // Rich FIRST arena brass/buzzer harmonics
                float raw = 0.44f * Mathf.Sin(2f * Mathf.PI * 165f * t) +
                            0.30f * Mathf.Sin(2f * Mathf.PI * 247.5f * t) +
                            0.18f * Mathf.Sin(2f * Mathf.PI * 330f * t) +
                            0.12f * Mathf.Sin(2f * Mathf.PI * 495f * t) +
                            0.08f * Mathf.Sin(2f * Mathf.PI * 660f * t);
                raw = (float)System.Math.Tanh(raw * 1.35f);
                lp += 0.22f * (raw - lp);
                data[i] = lp * atk * rel * 0.56f;
            }
            return CreateClip("SFX_MatchEnd", data);
        }

        private static AudioClip SynthHiveTipScore()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.44f);
            float[] data = new float[n];
            var rng = new System.Random(42);
            float thudPhase = 0f;
            float rattleLp = 0f;
            float[] notes = { 783.99f, 987.77f, 1174.66f }; // G5 - B5 - D6
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                // Layer 1: Physical mechanical Hive flip thump & polycarbonate rattle
                float fThud = Mathf.Lerp(130f, 52f, Mathf.Clamp01(t / 0.14f));
                thudPhase += 2f * Mathf.PI * fThud / SampleRate;
                float thudEnv = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 18f);
                float thud = Mathf.Sin(thudPhase) * thudEnv * 0.45f;

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                rattleLp += 0.18f * (noise - rattleLp);
                float rattleEnv = Mathf.Exp(-t * 22f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 34f * t));
                float rattle = rattleLp * rattleEnv * 0.14f;

                // Layer 2: Celebratory +20 scoring arpeggio starting at t=0.04s
                float chime = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float start = 0.035f + k * 0.068f;
                    if (t >= start)
                    {
                        float lt = t - start;
                        float env = Mathf.Min(1f, lt / 0.005f) * Mathf.Exp(-lt * 11f);
                        chime += (0.78f * Mathf.Sin(2f * Mathf.PI * notes[k] * lt) +
                                  0.22f * Mathf.Sin(2f * Mathf.PI * notes[k] * 2f * lt)) * env * 0.24f;
                    }
                }

                data[i] = Mathf.Clamp((thud + rattle + chime) * 0.85f, -0.95f, 0.95f);
            }
            return CreateClip("SFX_HiveTipScore", data);
        }

        private static AudioClip SynthRefereeAlarm()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.24f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)n;
                float f = u < 0.5f ? 880f : 660f;
                float subU = (u * 2f) % 1f;
                float env = Mathf.Sin(Mathf.PI * subU);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.44f;
            }
            return CreateClip("SFX_RefereeAlarm", data);
        }

        private static AudioClip SynthRefereeWhistle()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.44f);
            float[] data = new float[n];
            var rng = new System.Random(77);
            float breathLp = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float atk = Mathf.Min(1f, t / 0.014f);
                float rel = t > 0.34f ? Mathf.Clamp01((0.44f - t) / 0.10f) : 1f;
                // Authentic pea-whistle 28 Hz trill + slight pitch vibrato + airy breath
                float trill = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 28f * t);
                float freq = 2680f + 95f * Mathf.Sin(2f * Mathf.PI * 28f * t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                breathLp += 0.35f * (noise - breathLp);
                float sig = (0.82f * Mathf.Sin(phase) * trill + 0.14f * breathLp) * atk * rel;
                data[i] = sig * 0.38f;
            }
            return CreateClip("SFX_RefereeWhistle", data);
        }

        private static AudioClip SynthPollenPickup()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.088f);
            float[] data = new float[n];
            var rng = new System.Random(19);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)n;
                // Crisp rising hollow plastic Wiffle-ball pop
                float freq = Mathf.Lerp(320f, 610f, Mathf.Pow(u, 0.65f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 42f);
                float knock = Mathf.Sin(2f * Mathf.PI * 1380f * t) * Mathf.Exp(-t * 140f) * 0.35f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.25f * (noise - lp);
                data[i] = (0.72f * Mathf.Sin(phase) * env + knock + lp * Mathf.Exp(-t * 90f) * 0.15f) * 0.55f;
            }
            return CreateClip("SFX_PollenPickup", data);
        }

        private static AudioClip SynthPollenLaunch()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.185f);
            float[] data = new float[n];
            var rng = new System.Random(31);
            float thumpPhase = 0f;
            float whirrPhase = 0f;
            float airLp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                // 1. Punchy pneumatic/flywheel compression pop
                float fThump = Mathf.Lerp(195f, 54f, Mathf.Clamp01(t / 0.075f));
                thumpPhase += 2f * Mathf.PI * fThump / SampleRate;
                float thump = Mathf.Sin(thumpPhase) * Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t * 34f) * 0.62f;

                // 2. Flywheel bite & quick pitch dip
                float fWhirr = Mathf.Lerp(1650f, 980f, Mathf.Clamp01(t / 0.09f));
                whirrPhase += 2f * Mathf.PI * fWhirr / SampleRate;
                float whirr = Mathf.Sin(whirrPhase) * Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 28f) * 0.22f;

                // 3. Crisp air whoosh
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                airLp += 0.24f * (noise - airLp);
                float whoosh = airLp * Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 20f) * 0.34f;

                data[i] = Mathf.Clamp((thump + whirr + whoosh) * 0.85f, -0.95f, 0.95f);
            }
            return CreateClip("SFX_PollenLaunch", data);
        }

        private static AudioClip SynthPollenSpit()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.105f);
            float[] data = new float[n];
            var rng = new System.Random(53);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)n;
                float freq = Mathf.Lerp(430f, 185f, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 34f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.20f * (noise - lp);
                data[i] = (0.68f * Mathf.Sin(phase) + 0.25f * lp) * env * 0.52f;
            }
            return CreateClip("SFX_PollenSpit", data);
        }

        private static AudioClip SynthNectarPass()
        {
            int n = Mathf.RoundToInt(SampleRate * 0.165f);
            float[] data = new float[n];
            var rng = new System.Random(67);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)n;
                // Deeper hollow Nectar ball rising through upper sorting chute
                float freq = Mathf.Lerp(175f, 325f, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 17f);
                float clunk = Mathf.Sin(2f * Mathf.PI * 760f * t) * Mathf.Exp(-t * 85f) * 0.30f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.16f * (noise - lp);
                data[i] = (0.62f * Mathf.Sin(phase) * env + clunk + lp * env * 0.22f) * 0.52f;
            }
            return CreateClip("SFX_NectarPass", data);
        }

        private static AudioClip SynthServoWhirr(string name, float fStart, float fEnd, float duration)
        {
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[n];
            var rng = new System.Random(83);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)n;
                float freq = Mathf.Lerp(fStart, fEnd, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Min(1f, t / 0.012f) * Mathf.Min(1f, (duration - t) / 0.030f);
                float gear = 0.58f * Mathf.Sin(phase) + 0.24f * Mathf.Sin(phase * 2.02f) + 0.10f * Mathf.Sin(phase * 3f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.18f * (noise - lp);
                data[i] = (gear * 0.72f + lp * 0.20f) * env * 0.32f;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthBallImpact(string name, float f1, float f2, float duration, int seed)
        {
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[n];
            var rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float atk = Mathf.Min(1f, t / 0.0012f);
                float mode1 = Mathf.Sin(2f * Mathf.PI * f1 * t) * Mathf.Exp(-t * 95f);
                float mode2 = Mathf.Sin(2f * Mathf.PI * f2 * t) * Mathf.Exp(-t * 145f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.32f * (noise - lp);
                float click = lp * Mathf.Exp(-t * 210f);
                data[i] = (0.52f * mode1 + 0.28f * mode2 + 0.22f * click) * atk * 0.55f;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthDriveLoop()
        {
            // Exact 1.0 s integer-cycle seamless loop for smooth brushless DC + belt purr
            int n = SampleRate;
            float[] data = new float[n];
            var rng = new System.Random(91);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float motor = 0.42f * Mathf.Sin(2f * Mathf.PI * 118f * t) +
                              0.26f * Mathf.Sin(2f * Mathf.PI * 236f * t) +
                              0.14f * Mathf.Sin(2f * Mathf.PI * 354f * t) +
                              0.08f * Mathf.Sin(2f * Mathf.PI * 472f * t);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.07f * (noise - lp);
                data[i] = (motor * 0.72f + lp * 0.45f) * 0.45f;
            }
            return CreateClip("SFX_DriveLoop", data);
        }

        private static AudioClip SynthIntakeLoop()
        {
            // Exact 0.5 s integer-cycle seamless loop for soft silicone star roller whir
            int n = SampleRate / 2;
            float[] data = new float[n];
            var rng = new System.Random(97);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                // Gentle 26 Hz silicone paddle flutter over soft brushless belt hum
                float flutter = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 26f * t);
                float hum = 0.45f * Mathf.Sin(2f * Mathf.PI * 104f * t) +
                            0.25f * Mathf.Sin(2f * Mathf.PI * 208f * t);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.14f * (noise - lp);
                data[i] = (hum * 0.55f + lp * 0.45f) * flutter * 0.42f;
            }
            return CreateClip("SFX_IntakeLoop", data);
        }
    }

    /// <summary>
    /// Lightweight per-ball collision relay attached at runtime by BioBuzzAudioManager
    /// to trigger subtle velocity-scaled hollow plastic Pollen / Nectar bounce clacks.
    /// </summary>
    public class BioBuzzBallImpactRelay : MonoBehaviour
    {
        private BioBuzzAudioManager audioManager;
        private bool isNectar;

        internal void Configure(BioBuzzAudioManager manager, bool nectar)
        {
            audioManager = manager;
            isNectar = nectar;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (audioManager == null || collision == null) return;
            audioManager.NotifyBallImpact(isNectar, collision.relativeVelocity.magnitude);
        }
    }
}
