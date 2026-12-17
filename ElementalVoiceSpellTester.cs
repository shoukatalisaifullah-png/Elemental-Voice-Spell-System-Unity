using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ElementalMagicSystem
{
    [DisallowMultipleComponent]
    public class ElementalVoiceSpellTester : MonoBehaviour
    {
        [Header("Target Controller")]
        [Tooltip("Test karne ke liye ElementalVoiceSpellController assign karein (khali ho to scene mein dhoondega)")]
        [SerializeField] private ElementalVoiceSpellController spellController;

        [Header("Quick Single Spell Test")]
        [Tooltip("Kisi bhi spell ka naam ya alias likh kar test karein, maslan 'Tidal Wave' ya 'meteor'")]
        [SerializeField] private string customPhraseToTest = "Fireball";

        [Header("Demo & Buyer Verification Options")]
        [Tooltip("Game view mein chhota demo panel dikhayein taake buyer buttons se test kar sake")]
        [SerializeField] private bool showOnScreenDemoPanel = true;

        [Tooltip("Automatic sequence test mein har spell ke darmiyan wait time (seconds)")]
        [SerializeField, Range(0.35f, 3.0f)] private float autoSequenceStepDelay = 0.65f;

        private readonly List<string> _testLogs = new List<string>(32);
        private Coroutine _autoTestRoutine;
        private Vector2 _logScrollPos;

        private static readonly string[] SampleVoicePhrases =
        {
            "Fireball",
            "Flame Whip",
            "Inferno Wave",
            "Blazing Shield",
            "meteor",
            "Ember Dash",
            "Water Blade",
            "Tidal Wave",
            "Aqua Prison",
            "freeze",
            "Healing Rain",
            "mist",
            "Rock Spike",
            "Stone Armor",
            "Earthquake",
            "Sandstorm",
            "boulder",
            "Mud Trap",
            "Wind Slash",
            "cyclone",
            "Gale Force",
            "levitation",
            "Silent Breeze",
            "vacuum"
        };

        private void Awake()
        {
            ResolveController();
            HookControllerEvents(true);
        }

        private void OnEnable()
        {
            ResolveController();
            HookControllerEvents(true);
        }

        private void OnDisable()
        {
            StopAutoSequenceTest();
            HookControllerEvents(false);
        }

        private void OnDestroy()
        {
            StopAutoSequenceTest();
            HookControllerEvents(false);
        }

        private void ResolveController()
        {
            if (spellController == null)
            {
                spellController = GetComponent<ElementalVoiceSpellController>();
            }

            if (spellController == null)
            {
                spellController = FindFirstObjectByType<ElementalVoiceSpellController>();
            }
        }

        private void HookControllerEvents(bool subscribe)
        {
            if (spellController == null)
            {
                return;
            }

            if (subscribe)
            {
                spellController.onAnySpellCast.RemoveListener(HandleSpellCast);
                spellController.onAnySpellCast.AddListener(HandleSpellCast);

                spellController.onUnrecognizedPhrase.RemoveListener(HandleUnrecognizedPhrase);
                spellController.onUnrecognizedPhrase.AddListener(HandleUnrecognizedPhrase);

                spellController.onBlockedPhrase.RemoveListener(HandleBlockedPhrase);
                spellController.onBlockedPhrase.AddListener(HandleBlockedPhrase);
            }
            else
            {
                spellController.onAnySpellCast.RemoveListener(HandleSpellCast);
                spellController.onUnrecognizedPhrase.RemoveListener(HandleUnrecognizedPhrase);
                spellController.onBlockedPhrase.RemoveListener(HandleBlockedPhrase);
            }
        }

        private void HandleSpellCast(ElementalSpell spell)
        {
            if (spell != null)
            {
                AddLog($"[CAST OK] {spell.spellName} ({spell.element})");
            }
        }

        private void HandleUnrecognizedPhrase(string phrase)
        {
            AddLog($"[UNRECOGNIZED] '{phrase}'");
        }

        private void HandleBlockedPhrase(string phrase)
        {
            AddLog($"[BLOCKED CLEAN] '{phrase}'");
        }

        [ContextMenu("Test Custom Phrase")]
        public void TestCustomPhrase()
        {
            ResolveController();
            if (spellController == null)
            {
                AddLog("[ERROR] ElementalVoiceSpellController not found in scene.");
                return;
            }

            if (string.IsNullOrWhiteSpace(customPhraseToTest))
            {
                AddLog("[INFO] Custom phrase is empty.");
                return;
            }

            bool result = spellController.OnVoicePhraseRecognized(customPhraseToTest);
            AddLog($"[TEST PHRASE] '{customPhraseToTest}' -> Casted: {result}");
        }

        [ContextMenu("Test All 24 Spells Once (Reset Cooldowns First)")]
        public void TestAll24SpellsImmediate()
        {
            ResolveController();
            if (spellController == null)
            {
                AddLog("[ERROR] ElementalVoiceSpellController not found in scene.");
                return;
            }

            spellController.ResetAllCooldowns();
            int passed = 0;

            for (int i = 0; i < SampleVoicePhrases.Length; i++)
            {
                string phrase = SampleVoicePhrases[i];
                bool ok = spellController.OnVoicePhraseRecognized(phrase);
                if (ok)
                {
                    passed++;
                }
            }

            AddLog($"[SUMMARY] Immediate 24-Spell Test Passed: {passed}/{SampleVoicePhrases.Length}");
        }

        public void StartAutoSequenceTest()
        {
            ResolveController();
            if (spellController == null)
            {
                AddLog("[ERROR] ElementalVoiceSpellController not found in scene.");
                return;
            }

            StopAutoSequenceTest();
            _autoTestRoutine = StartCoroutine(RunAutoSequenceRoutine());
        }

        public void StopAutoSequenceTest()
        {
            if (_autoTestRoutine != null)
            {
                try
                {
                    StopCoroutine(_autoTestRoutine);
                }
                catch
                {
                    // Ignore if already finished
                }

                _autoTestRoutine = null;
            }
        }

        private IEnumerator RunAutoSequenceRoutine()
        {
            AddLog("[AUTO DEMO] Starting 24-spell sequence demo...");
            int passed = 0;

            for (int i = 0; i < SampleVoicePhrases.Length; i++)
            {
                if (spellController == null || !isActiveAndEnabled)
                {
                    yield break;
                }

                spellController.ResetAllCooldowns();
                string phrase = SampleVoicePhrases[i];
                bool ok = spellController.OnVoicePhraseRecognized(phrase);
                if (ok)
                {
                    passed++;
                }

                float waitTime = Mathf.Max(0.25f, autoSequenceStepDelay);
                float elapsed = 0f;
                while (elapsed < waitTime)
                {
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }

            AddLog($"[AUTO DEMO DONE] Passed: {passed}/{SampleVoicePhrases.Length}");
            _autoTestRoutine = null;
        }

        [ContextMenu("Run Guard & Cooldown Sanity Check")]
        public void RunGuardAndCooldownCheck()
        {
            ResolveController();
            if (spellController == null)
            {
                AddLog("[ERROR] ElementalVoiceSpellController not found in scene.");
                return;
            }

            spellController.ResetAllCooldowns();
            bool firstCast = spellController.OnVoicePhraseRecognized("Fireball");
            bool immediateRepeat = spellController.OnVoicePhraseRecognized("Fireball");
            bool unsafeCheck = spellController.OnVoicePhraseRecognized("nsfw test");
            bool unknownCheck = spellController.OnVoicePhraseRecognized("random unknown word");

            AddLog($"[CHECK] First:{firstCast} | CooldownBlock:{!immediateRepeat} | UnsafeBlock:{!unsafeCheck} | UnknownReject:{!unknownCheck}");
        }

        private void AddLog(string message)
        {
            string entry = $"[{DateTime.Now:HH:mm:ss}] {message}";
            _testLogs.Insert(0, entry);
            if (_testLogs.Count > 30)
            {
                _testLogs.RemoveAt(_testLogs.Count - 1);
            }

            Debug.Log(entry);
        }

        private void OnGUI()
        {
            if (!showOnScreenDemoPanel)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(15, 15, 360, 340), GUI.skin.box);
            GUILayout.Label("<b>Elemental Voice Spell Buyer Demo</b>");

            customPhraseToTest = GUILayout.TextField(customPhraseToTest ?? string.Empty);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Test Phrase"))
            {
                TestCustomPhrase();
            }
            if (GUILayout.Button("Test All 24"))
            {
                TestAll24SpellsImmediate();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Auto Demo (24)"))
            {
                StartAutoSequenceTest();
            }
            if (GUILayout.Button("Guard Check"))
            {
                RunGuardAndCooldownCheck();
            }
            if (GUILayout.Button("Reset CD"))
            {
                spellController?.ResetAllCooldowns();
                AddLog("[RESET] All spell cooldowns reset.");
            }
            GUILayout.EndHorizontal();

            _logScrollPos = GUILayout.BeginScrollView(_logScrollPos, GUILayout.Height(210));
            for (int i = 0; i < _testLogs.Count; i++)
            {
                GUILayout.Label(_testLogs[i]);
            }
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }
    }
}
