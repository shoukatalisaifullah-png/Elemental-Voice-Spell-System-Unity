Elemental Voice Spell System — Buyer Guide

​Here is a simple, straightforward guide for anyone buying and testing these two Unity C# scripts. It explains what each script does, how to hook it up in a scene, and how to test all 24 spells without needing a full voice recognition setup first.

​What Is Inside This Package

​You get two C# scripts under the ElementalMagicSystem namespace:

​1. ElementalVoiceSpellController.cs — The main script that listens to the mic, checks spoken words against 24 spells, respects cooldowns and spam limits, keeps text clean, and spawns or reuses spell objects.

​2. ElementalVoiceSpellTester.cs — A ready-made testing script for buyers so you can test every spell, check cooldowns, and see live logs right away.

​Script 1: ElementalVoiceSpellController.cs (Main Script)

​Basic Info

​File Name: ElementalVoiceSpellController.cs

​Component: 

ElementalVoiceSpellController (only one per GameObject)

​Elements Covered: Fire, Water, Earth, and Wind (6 spells each = 24 total)

​The 24 Default Spells

​Fire (6): Fireball, Flame Whip, Inferno Wave, Blazing Shield, Meteor Strike, Ember Dash

​Water (6): Water Blade, Tidal Wave, Aqua Prison, Frost Freeze, Healing Rain, Mist Veil

​Earth (6): Rock Spike, Stone Armor, Earthquake, Sandstorm, Boulder Toss, Mud Trap

​Wind (6): Wind Slash, Tornado, Gale Force, Air Step, Silent Breeze, Vacuum Pulse

​How It Works in Plain Terms

​Voice & Word Matching: When text comes in from a speech-to-text tool or test call, the script cleans up spaces and casing, checks for unwanted words, and looks for a matching spell name or nickname (like "fire ball", "meteor", "freeze", "cyclone", or "boulder").

​Clean Word Guard: If enableCleanPhraseFilter is turned on, phrases containing blocked words are stopped before any spell can fire. If requireRegisteredSpellMatch is on, random words that do not match a spell will not cast anything.

​Cooldowns & Spam Limits: Each spell has its own cooldown time in seconds. There is also a short gap between casts (spellTriggerCooldown), a limit on how many casts can happen per second (maxCastsPerSecond), and a cap on queued phrases (maxQueuedPhrases) so rapid input does not flood the game.

​Object Pooling & Cleanup: When useObjectPooling is turned on, spell prefabs get reused instead of being created and destroyed over and over. Timers are tracked per object and cleaned up when disabled, destroyed, or when quitting the game.

​Events You Can Hook Up: Each ElementalSpell has its own onCast event, and the controller has onAnySpellCast, onUnrecognizedPhrase, onBlockedPhrase, onMicVolumeChanged, and onVoiceActivityDetected.

​Helpful Public Methods

​OnVoicePhraseRecognized(string spokenText) — Runs on Unity's main thread and tries to match and cast a spell right away.

​EnqueueVoicePhrase(string spokenText) — Safe to call from another thread or a speech plugin callback; puts the text in line so Update() handles it on the main thread.

​TryCastSpell(ElementalSpell spell) / TryCastSpellByName(string spellName) — Casts a spell directly if it is not on cooldown.

​StartMicrophone() / StopMicrophone() — Starts or stops microphone recording.

​ResetAllCooldowns() — Clears cooldown timers on all spells.

​Script 2: ElementalVoiceSpellTester.cs
(Buyer Testing Script)

​Basic Info

​File Name: ElementalVoiceSpellTester.cs
​Component: ElementalVoiceSpellTester (only one per GameObject)

​Purpose: Lets a buyer test all 24 spells, cooldowns, and blocked words without setting up a speech-to-text plugin first.

​What You Can Test With It
​Single Phrase Test: Type any spell name or alias in Custom Phrase To Test (or in the on-screen box) and run TestCustomPhrase() or click Test Phrase.

​Test All 24 at Once: Run TestAll24SpellsImmediate() or click Test All 24 to reset cooldowns and fire all 24 sample spell phrases in one go, then check the pass count.

​Step-by-Step Demo: Click Auto Demo (24) to run through all 24 spells one by one with a pause (autoSequenceStepDelay) between them.

​Cooldown & Guard Check: Click Guard Check (or run RunGuardAndCooldownCheck()) to see a quick check of a normal cast, an immediate repeat blocked by cooldown, a blocked unsafe phrase, and an unknown phrase.

​On-Screen Panel & Logs: When showOnScreenDemoPanel is checked, a small control box and log list appear in the top-left corner during Play Mode, and messages are also printed to the Unity Console.

​Quick Setup in Unity
​1. Create an empty GameObject in your scene (for example, SpellSystem) and attach ElementalVoiceSpellController.cs.

​2. Assign a Cast Origin transform where spells should spawn (if left empty, it uses the controller's own transform). If the Spells list is empty, right-click the component and pick Populate Default 24 Elemental Spells.

​3. Attach ElementalVoiceSpellTester.cs to the same GameObject (or a separate test object) and drag in the ElementalVoiceSpellController if it is not already found automatically.

​4. Enter Play Mode and click Test All 24, Auto Demo (24), or Guard Check to see it working.

​Connecting Your Speech-to-Text Tool
​Once you connect your own voice-to-text code, send recognized text into the controller like this


// Use this when your code is already on Unity's main thread:
voiceSpellController.OnVoicePhraseRecognized(recognizedText);

// Use this when a speech plugin or background thread sends back text:
voiceSpellController.EnqueueVoicePhrase(recognizedText);
