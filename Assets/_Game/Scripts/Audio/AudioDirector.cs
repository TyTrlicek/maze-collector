using UnityEngine;

namespace MazeCollector
{
    /// <summary>Plays the ambient pad and reacts to game events with the procedural sound effects.</summary>
    [DefaultExecutionOrder(-150)]
    public sealed class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        AudioSource _ambient, _sfx, _heart;
        AudioClip _gate, _win, _locked, _tick, _caught, _shieldOn, _shieldOff, _shieldReady;
        PlayerShield _shield;
        AudioClip[] _pickups;
        AudioClip[] _steps;
        bool _gateAnnounced;

        void Awake()
        {
            Instance = this;
            AudioListener.volume = GameSettings.MasterVolume;

            _ambient = gameObject.AddComponent<AudioSource>();
            _ambient.clip = ProceduralAudio.AmbientPad();
            _ambient.loop = true;
            _ambient.volume = 0f;
            _ambient.spatialBlend = 0f;
            _ambient.Play();

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.spatialBlend = 0f;
            _sfx.playOnAwake = false;
            _sfx.ignoreListenerPause = true;

            _heart = gameObject.AddComponent<AudioSource>();
            _heart.clip = ProceduralAudio.Heartbeat();
            _heart.loop = true;
            _heart.volume = 0f;
            _heart.spatialBlend = 0f;
            _heart.Play();

            _caught = ProceduralAudio.Caught();
            _shieldOn = ProceduralAudio.ShieldOn();
            _shieldOff = ProceduralAudio.ShieldOff();
            _shieldReady = ProceduralAudio.ShieldReady();
            _gate = ProceduralAudio.GateOpen();
            _win = ProceduralAudio.Win();
            _locked = ProceduralAudio.Locked();
            _tick = ProceduralAudio.Tick();
            _pickups = new AudioClip[10];
            for (int i = 0; i < _pickups.Length; i++) _pickups[i] = ProceduralAudio.Pickup(i);
            _steps = new[] { ProceduralAudio.Footstep(0), ProceduralAudio.Footstep(1), ProceduralAudio.Footstep(2) };
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.CountChanged += OnCountChanged;
            gm.Won += OnWon;

            _shield = FindFirstObjectByType<PlayerShield>();
            if (_shield != null)
            {
                _shield.Activated += OnShieldOn;
                _shield.Ended += OnShieldOff;
                _shield.BecameReady += OnShieldReady;
            }
        }

        void OnShieldOn() => _sfx.PlayOneShot(_shieldOn, 0.8f);
        void OnShieldOff() => _sfx.PlayOneShot(_shieldOff, 0.7f);
        void OnShieldReady() => _sfx.PlayOneShot(_shieldReady, 0.7f);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_shield != null)
            {
                _shield.Activated -= OnShieldOn;
                _shield.Ended -= OnShieldOff;
                _shield.BecameReady -= OnShieldReady;
            }
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.CountChanged -= OnCountChanged;
            gm.Won -= OnWon;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            float target = 0.32f;
            if (gm != null && gm.State == GameState.Paused) target = 0.12f;
            _ambient.volume = Mathf.MoveTowards(_ambient.volume, target, Time.unscaledDeltaTime * 0.15f);

            float threat = Enemy.Current != null && gm != null && gm.State == GameState.Playing ? Enemy.Current.Threat : 0f;
            _heart.volume = Mathf.MoveTowards(_heart.volume, threat * 0.9f, Time.unscaledDeltaTime * 1.5f);
            _heart.pitch = 0.9f + 0.4f * threat;
        }

        void OnCountChanged(int collected, int total)
        {
            if (collected < total) _gateAnnounced = false;
            if (total > 0 && collected >= total && !_gateAnnounced)
            {
                _gateAnnounced = true;
                _sfx.PlayOneShot(_gate, 0.75f);
            }
        }

        void OnWon() => _sfx.PlayOneShot(_win, 0.9f);

        public void PlayPickup(int index)
        {
            _sfx.PlayOneShot(_pickups[Mathf.Clamp(index, 0, _pickups.Length - 1)], 0.9f);
        }

        public void PlayStep(bool flip)
        {
            _sfx.pitch = 1f;
            _sfx.PlayOneShot(_steps[Random.Range(0, _steps.Length)], flip ? 0.42f : 0.36f);
        }

        public void PlayCaught() => _sfx.PlayOneShot(_caught, 0.9f);
        public void PlayLocked() => _sfx.PlayOneShot(_locked, 0.8f);
        public void PlayTick() => _sfx.PlayOneShot(_tick, 0.6f);
    }
}
