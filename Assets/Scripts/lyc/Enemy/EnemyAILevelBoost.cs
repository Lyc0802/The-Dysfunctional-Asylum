using UnityEngine;

namespace Asylum.Enemies
{
    // One shared Commander effect: refresh its duration rather than stacking levels per caster.
    public static class EnemyAILevelBoost
    {
        private static int levels;
        private static float expiresAt;
        public static int Bonus => Time.time < expiresAt ? levels : 0;
        public static float RemainingSeconds => Mathf.Max(0, expiresAt - Time.time);

        public static void Apply(int amount, float seconds)
        {
            if (amount <= 0 || seconds <= 0) return;
            levels = Mathf.Max(Bonus, amount);
            expiresAt = Mathf.Max(expiresAt, Time.time + seconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            levels = 0;
            expiresAt = 0;
        }
    }
}
