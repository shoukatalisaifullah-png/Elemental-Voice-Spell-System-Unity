using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ElementalMagicSystem
{
    public enum ElementType
    {
        Fire,
        Water,
        Earth,
        Wind
    }

    [Serializable]
    public class ElementalSpell
    {
        [Tooltip("Spell ka official naam, jaise 'Fireball'")]
        public string spellName = "Fireball";

        [Tooltip("Spell ka element")]
        public ElementType element = ElementType.Fire;

        [Tooltip("Alternative bolne ke tarike, jaise 'fire ball' ya 'meteor'")]
        public List<string> aliases = new List<string>();

        [Min(0f)]
        [Tooltip("Dobara cast karne se pehle wait time (seconds)")]
        public float cooldown = 1.5f;

        [Tooltip("Cast hone par spawn hone wala Prefab (VFX / projectile)")]
        public GameObject spellPrefab;

        [Min(0f)]
        [Tooltip("Prefab active rehne ka waqt (seconds; 0 = automatically deactivate/destroy na ho)")]
        public float prefabLifetime = 4f;

        [Tooltip("Is specific spell ke cast hone par chalne wale events")]
        public UnityEvent<ElementalSpell> onCast;

        [NonSerialized]
        public float lastCastTime = -999f;

        public bool IsOnCooldown(float currentTime)
        {
            return cooldown > 0f && currentTime < lastCastTime + cooldown;
        }

        public float RemainingCooldown(float currentTime)
        {
            if (cooldown <= 0f)
            {
                return 0f;
            }

            return Mathf.Max(0f, (lastCastTime + cooldown) - currentTime);
        }

        public void ResetCooldown()
        {
            lastCastTime = -999f;
        }
    }

    [DisallowMultipleComponent]
    public class ElementalVoiceSpellController : MonoBehaviour
    {
        private sealed class PooledSpellEntry
        {
            public readonly Queue<GameObject> InactiveInstances = new Queue<GameObject>();
            public int PooledCount;
        }

        [Header("Microphone Settings")]
        [Tooltip("Start par microphone automatically shuru karein")]
        [SerializeField] private bool autoStartMicrophone = true;

        [Tooltip("Microphone audio sample rate (Hz)")]
        [SerializeField, Range(8000, 48000)] private int sampleRate = 16000;

        [Tooltip("Looping microphone clip ki lambai (seconds)")]
        [SerializeField, Range(1, 30)] private int recordingLengthSec = 5;

        [Tooltip("Voice activity detect karne ke liye RMS volume threshold")]
        [SerializeField, Range(0.001f, 0.5f)] private float voiceLevelThreshold = 0.02f;

        [Tooltip("Do consecutive spells ke darmiyan minimum gap (seconds)")]
        [SerializeField, Min(0f)] private float spellTriggerCooldown = 0.30f;

        [Header("Crash, Glitch & Spam Protection")]
        [Tooltip("Ek second mein maximum kitne spells cast ho sakte hain (0 = unlimited)")]
        [SerializeField, Range(0, 20)] private int maxCastsPerSecond = 4;

        [Tooltip("Queued phrases ki maximum limit taake memory na bhare")]
        [SerializeField, Range(1, 100)] private int maxQueuedPhrases = 25;

        [Tooltip("GC spikes aur instantiation glitches kam karne ke liye object pooling use karein")]
        [SerializeField] private bool useObjectPooling = true;

        [Tooltip("Har spell ke liye maximum pooled objects")]
        [SerializeField, Range(1, 32)] private int maxPoolSizePerSpell = 8;

        [Tooltip("Game pause ya timeScale change ke bawajood lifetime timer chalayein")]
        [SerializeField] private bool useUnscaledLifetime = false;

        [Header("Clean / Safe Voice Guard")]
        [Tooltip("Unwanted ya unsafe words ko block karein")]
        [SerializeField] private bool enableCleanPhraseFilter = true;

        [Tooltip("Sirf registered spell name ya alias match hone par hi aage barhein")]
        [SerializeField] private bool requireRegisteredSpellMatch = true;

        [Tooltip("Blocked words/phrases ki list")]
        [SerializeField] private List<string> blockedWords = new List<string>();

        [Header("Casting Settings")]
        [Tooltip("Jahan se spell prefab spawn hoga (khali ho to yeh GameObject use hoga)")]
        [SerializeField] private Transform castOrigin;

        [Tooltip("Editor mein F1 dabakar 'Fireball' test karein")]
        [SerializeField] private bool enableEditorTestKeys = true;

        [Header("24 Elemental Spells")]
        [SerializeField] private List<ElementalSpell> spells = new List<ElementalSpell>();

        [Header("Global Events")]
        public UnityEvent<ElementalSpell> onAnySpellCast;
        public UnityEvent<string> onUnrecognizedPhrase;
        public UnityEvent<string> onBlockedPhrase;
        public UnityEvent<float> onMicVolumeChanged;
        public UnityEvent onVoiceActivityDetected;

        private AudioClip _micClip;
        private string _selectedMicDevice;
        private volatile bool _isMicRecording;
        private volatile bool _isQuitting;
        private float _lastSuccessfulCastTime = -999f;

        private readonly float[] _sampleBuffer = new float[256];
        private readonly Queue<float> _recentCastTimestamps = new Queue<float>(32);

        private readonly Dictionary<string, ElementalSpell> _phraseLookup =
            new Dictionary<string, ElementalSpell>(StringComparer.Ordinal);

        private readonly Dictionary<ElementalSpell, PooledSpellEntry> _spellPools =
            new Dictionary<ElementalSpell, PooledSpellEntry>();

        private readonly Dictionary<GameObject, Coroutine> _activeReleaseCoroutines =
            new Dictionary<GameObject, Coroutine>();

        private readonly HashSet<string> _blockedWordSet =
            new HashSet<string>(StringComparer.Ordinal);

        private readonly ConcurrentQueue<string> _pendingSpokenPhrases =
            new ConcurrentQueue<string>();

        private static readonly string[] DefaultBlockedWords =
        {
            "nsfw", "explicit", "adult", "xxx", "porn", "nude", "sex", "sexy",
            "fuck", "shit", "bitch", "asshole", "bastard", "dick", "cock", "pussy",
            "whore", "slut", "cunt", "fag", "faggot", "rape", "molest"
        };

        public bool IsMicRecording => _isMicRecording && !_isQuitting;

        private void Awake()
        {
            _isQuitting = false;
            EnsureCastOrigin();

            if (blockedWords == null)
            {
                blockedWords = new List<string>();
            }

            if (blockedWords.Count == 0)
            {
                blockedWords.AddRange(DefaultBlockedWords);
            }

            if (spells == null)
            {
                spells = new List<ElementalSpell>();
            }

            if (spells.Count == 0)
            {
                PopulateDefault24Spells();
            }
            else
            {
                RebuildPhraseLookup();
            }

            RebuildBlockedWordSet();
            ResetAllCooldowns();
        }

        private void OnValidate()
        {
            sampleRate = Mathf.Clamp(sampleRate, 8000, 48000);
            recordingLengthSec = Mathf.Clamp(recordingLengthSec, 1, 30);
            voiceLevelThreshold = Mathf.Clamp(voiceLevelThreshold, 0.001f, 0.5f);
            spellTriggerCooldown = Mathf.Max(0f, spellTriggerCooldown);
            maxCastsPerSecond = Mathf.Clamp(maxCastsPerSecond, 0, 20);
            maxQueuedPhrases = Mathf.Clamp(maxQueuedPhrases, 1, 100);
            maxPoolSizePerSpell = Mathf.Clamp(maxPoolSizePerSpell, 1, 32);

            if (spells != null)
            {
                for (int i = 0; i < spells.Count; i++)
                {
                    ElementalSpell spell = spells[i];
                    if (spell != null)
                    {
                        spell.cooldown = Mathf.Max(0f, spell.cooldown);
                        spell.prefabLifetime = Mathf.Max(0f, spell.prefabLifetime);
                    }
                }
            }

            RebuildPhraseLookup();
            RebuildBlockedWordSet();
        }

        private void OnEnable()
        {
            if (_isQuitting)
            {
                return;
            }

            ClearPendingPhrases();
            PruneDestroyedReleaseCoroutines();

            if (autoStartMicrophone && !_isMicRecording)
            {
                StartMicrophone();
            }
        }

        private void Start()
        {
            if (autoStartMicrophone && !_isQuitting && !_isMicRecording)
            {
                StartMicrophone();
            }
        }

        private void Update()
        {
            if (_isQuitting)
            {
                return;
            }

            ProcessQueuedVoicePhrases();

            if (_isMicRecording)
            {
                MonitorMicrophoneInput();
            }

            if (enableEditorTestKeys && Input.GetKeyDown(KeyCode.F1))
            {
                EnqueueVoicePhrase("Fireball");
            }
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
            ClearPendingPhrases();
            StopMicrophone();
            StopAllReleaseCoroutines();
            ClearAllPools();
        }

        private void OnDisable()
        {
            ClearPendingPhrases();
            StopMicrophone();
            StopAllReleaseCoroutines();
        }

        private void OnDestroy()
        {
            _isQuitting = true;
            ClearPendingPhrases();
            StopMicrophone();
            StopAllReleaseCoroutines();
            ClearAllPools();
        }

        private void EnsureCastOrigin()
        {
            if (castOrigin == null)
            {
                castOrigin = transform;
            }
        }

        private void ClearPendingPhrases()
        {
            while (_pendingSpokenPhrases.TryDequeue(out _))
            {
                // Discard stale phrases on disable/quit
            }
        }

        /// <summary>
        /// Kisi bhi thread ya speech-to-text callback se safe tarike se phrase queue karein.
        /// </summary>
        public void EnqueueVoicePhrase(string spokenText)
        {
            if (_isQuitting || !isActiveAndEnabled || string.IsNullOrWhiteSpace(spokenText))
            {
                return;
            }

            while (_pendingSpokenPhrases.Count >= maxQueuedPhrases)
            {
                if (!_pendingSpokenPhrases.TryDequeue(out _))
                {
                    break;
                }
            }

            _pendingSpokenPhrases.Enqueue(spokenText);
        }

        /// <summary>
        /// Main thread par voice phrase ko clean/safe check aur spell match karke cast karega.
        /// </summary>
        public bool OnVoicePhraseRecognized(string spokenText)
        {
            if (_isQuitting || string.IsNullOrWhiteSpace(spokenText))
            {
                return false;
            }

            string normalizedInput = NormalizeText(spokenText);
            if (string.IsNullOrEmpty(normalizedInput))
            {
                return false;
            }

            if (enableCleanPhraseFilter && !IsPhraseClean(normalizedInput))
            {
                Debug.LogWarning($"[VoiceSpell] Blocked unsafe/unwanted voice phrase: '{spokenText}'");
                SafeInvokeStringEvent(onBlockedPhrase, spokenText);
                return false;
            }

            if (_phraseLookup.Count == 0 && spells != null && spells.Count > 0)
            {
                RebuildPhraseLookup();
            }

            ElementalSpell matchedSpell = FindMatchingSpell(normalizedInput);
            if (matchedSpell == null)
            {
                if (!requireRegisteredSpellMatch)
                {
                    Debug.LogWarning($"[VoiceSpell] Unrecognized spell phrase: '{spokenText}'");
                }

                SafeInvokeStringEvent(onUnrecognizedPhrase, spokenText);
                return false;
            }

            if (spellTriggerCooldown > 0f && Time.time - _lastSuccessfulCastTime < spellTriggerCooldown)
            {
                return false;
            }

            if (!CanCastUnderRateLimit(Time.time))
            {
                return false;
            }

            bool casted = TryCastSpell(matchedSpell);
            if (casted)
            {
                float now = Time.time;
                _lastSuccessfulCastTime = now;
                _recentCastTimestamps.Enqueue(now);
            }

            return casted;
        }

        public bool TryCastSpellByName(string spellName)
        {
            return OnVoicePhraseRecognized(spellName);
        }

        public bool TryCastSpell(ElementalSpell spell)
        {
            if (_isQuitting || spell == null)
            {
                return false;
            }

            float now = Time.time;
            if (spell.IsOnCooldown(now))
            {
                float rem = spell.RemainingCooldown(now);
                Debug.Log($"[VoiceSpell] '{spell.spellName}' is on cooldown ({rem:F1}s remaining).");
                return false;
            }

            spell.lastCastTime = now;
            Debug.Log($"[VoiceSpell] CAST: {spell.spellName} [{spell.element}]");

            if (spell.spellPrefab != null)
            {
                SpawnSpellObject(spell);
            }

            SafeInvokeSpellEvent(spell.onCast, spell);
            SafeInvokeSpellEvent(onAnySpellCast, spell);
            return true;
        }

        private void SpawnSpellObject(ElementalSpell spell)
        {
            if (spell == null || spell.spellPrefab == null)
            {
                return;
            }

            EnsureCastOrigin();
            Transform spawnTransform = castOrigin != null ? castOrigin : transform;
            Vector3 position = spawnTransform.position;
            Quaternion rotation = spawnTransform.rotation;

            try
            {
                if (!useObjectPooling)
                {
                    GameObject directInstance = Instantiate(spell.spellPrefab, position, rotation);
                    if (directInstance != null && spell.prefabLifetime > 0f)
                    {
                        Destroy(directInstance, spell.prefabLifetime);
                    }
                    return;
                }

                if (!_spellPools.TryGetValue(spell, out PooledSpellEntry pool))
                {
                    pool = new PooledSpellEntry();
                    _spellPools[spell] = pool;
                }

                GameObject instance = null;
                while (pool.InactiveInstances.Count > 0 && instance == null)
                {
                    instance = pool.InactiveInstances.Dequeue();
                    if (pool.PooledCount > 0)
                    {
                        pool.PooledCount--;
                    }
                }

                bool trackedInPool = false;

                if (instance == null)
                {
                    if (pool.PooledCount < maxPoolSizePerSpell)
                    {
                        instance = Instantiate(spell.spellPrefab, position, rotation);
                        if (instance != null)
                        {
                            pool.PooledCount++;
                            trackedInPool = true;
                        }
                    }
                    else
                    {
                        instance = Instantiate(spell.spellPrefab, position, rotation);
                        if (instance != null && spell.prefabLifetime > 0f)
                        {
                            Destroy(instance, spell.prefabLifetime);
                        }
                        return;
                    }
                }
                else
                {
                    CancelReleaseCoroutineFor(instance);
                    instance.transform.SetPositionAndRotation(position, rotation);
                    instance.SetActive(true);
                    pool.PooledCount++;
                    trackedInPool = true;
                }

                if (instance != null && spell.prefabLifetime > 0f && isActiveAndEnabled)
                {
                    CancelReleaseCoroutineFor(instance);
                    Coroutine releaseRoutine = StartCoroutine(
                        ReleasePooledInstanceAfterDelay(pool, instance, spell.prefabLifetime, trackedInPool)
                    );
                    _activeReleaseCoroutines[instance] = releaseRoutine;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VoiceSpell] Failed to spawn prefab for '{spell.spellName}': {ex.Message}");
            }
        }

        private IEnumerator ReleasePooledInstanceAfterDelay(
            PooledSpellEntry pool,
            GameObject instance,
            float delay,
            bool trackedInPool)
        {
            float elapsed = 0f;
            while (elapsed < delay)
            {
                if (_isQuitting || instance == null || !instance.activeInHierarchy)
                {
                    if (instance != null)
                    {
                        _activeReleaseCoroutines.Remove(instance);
                    }
                    if (pool != null && trackedInPool && pool.PooledCount > 0)
                    {
                        pool.PooledCount--;
                    }
                    yield break;
                }

                elapsed += useUnscaledLifetime ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }

            if (instance != null)
            {
                _activeReleaseCoroutines.Remove(instance);
            }

            if (_isQuitting || instance == null)
            {
                if (pool != null && trackedInPool && pool.PooledCount > 0)
                {
                    pool.PooledCount--;
                }
                yield break;
            }

            instance.SetActive(false);

            if (pool != null && trackedInPool && pool.InactiveInstances.Count < maxPoolSizePerSpell)
            {
                pool.InactiveInstances.Enqueue(instance);
            }
            else
            {
                if (pool != null && trackedInPool && pool.PooledCount > 0)
                {
                    pool.PooledCount--;
                }

                if (Application.isPlaying)
                {
                    Destroy(instance);
                }
            }
        }

        private void PruneDestroyedReleaseCoroutines()
        {
            if (_activeReleaseCoroutines.Count == 0)
            {
                return;
            }

            List<GameObject> staleKeys = null;
            foreach (KeyValuePair<GameObject, Coroutine> kvp in _activeReleaseCoroutines)
            {
                if (kvp.Key == null)
                {
                    staleKeys ??= new List<GameObject>();
                    staleKeys.Add(kvp.Key);
                }
            }

            if (staleKeys == null)
            {
                return;
            }

            for (int i = 0; i < staleKeys.Count; i++)
            {
                _activeReleaseCoroutines.Remove(staleKeys[i]);
            }
        }

        private void CancelReleaseCoroutineFor(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            if (_activeReleaseCoroutines.TryGetValue(instance, out Coroutine running))
            {
                if (running != null)
                {
                    try
                    {
                        StopCoroutine(running);
                    }
                    ca
