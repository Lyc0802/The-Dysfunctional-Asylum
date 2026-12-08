using System;
using Fusion;
using UnityEngine;

namespace Asylum.Enemies
{
    public struct EnemyRosterData : INetworkStruct
    {
        public int freddyCount, freddyAI, glitchCount, glitchAI, commanderCount, commanderAI;
    }

    public struct EnemySpawnSelection
    {
        public int count;
        public int aiLevel;
        public EnemySpawnSelection(int count, int aiLevel)
        {
            this.count = Mathf.Clamp(count, 0, EnemySpawnSession.MaximumCount);
            this.aiLevel = Mathf.Clamp(aiLevel, 0, EnemySpawnSession.MaximumAILevel);
        }
    }

    // Session data survives scene loading, but starts fresh on the next application / Play session.
    public static class EnemySpawnSession
    {
        public const int MaximumAILevel = 20;
        public const int MaximumCount = 99;
        private static EnemySpawnSelection freddy, glitch, commander;
        public static bool HasSelection { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { HasSelection = false; Changed = null; }

        public static void ResetDefaults()
        {
            freddy = new EnemySpawnSelection(1, 1);
            glitch = new EnemySpawnSelection(0, 1);
            commander = new EnemySpawnSelection(0, 1);
            HasSelection = true;
            Changed?.Invoke();
        }

        public static bool TryGet(PCPlayerCharacter character, out EnemySpawnSelection selection)
        {
            selection = default;
            if (!HasSelection) return false;
            switch (character)
            {
                case PCPlayerCharacter.Freddy: selection = freddy; return true;
                case PCPlayerCharacter.Glitch: selection = glitch; return true;
                case PCPlayerCharacter.Commander: selection = commander; return true;
                default: return false;
            }
        }

        public static void Set(PCPlayerCharacter character, int count, int aiLevel)
        {
            if (!HasSelection) ResetDefaults();
            var selection = new EnemySpawnSelection(count, aiLevel);
            switch (character)
            {
                case PCPlayerCharacter.Freddy: freddy = selection; break;
                case PCPlayerCharacter.Glitch: glitch = selection; break;
                case PCPlayerCharacter.Commander: commander = selection; break;
            }
            Changed?.Invoke();
        }

        public static EnemyRosterData ToNetworkData() => new EnemyRosterData
        {
            freddyCount = freddy.count, freddyAI = freddy.aiLevel,
            glitchCount = glitch.count, glitchAI = glitch.aiLevel,
            commanderCount = commander.count, commanderAI = commander.aiLevel
        };

        public static void ApplyNetworkData(EnemyRosterData data)
        {
            var f = new EnemySpawnSelection(data.freddyCount, data.freddyAI);
            var g = new EnemySpawnSelection(data.glitchCount, data.glitchAI);
            var c = new EnemySpawnSelection(data.commanderCount, data.commanderAI);
            bool changed = !HasSelection || f.count != freddy.count || f.aiLevel != freddy.aiLevel ||
                g.count != glitch.count || g.aiLevel != glitch.aiLevel || c.count != commander.count || c.aiLevel != commander.aiLevel;
            freddy = f; glitch = g; commander = c; HasSelection = true;
            if (changed) Changed?.Invoke();
        }
    }
}
