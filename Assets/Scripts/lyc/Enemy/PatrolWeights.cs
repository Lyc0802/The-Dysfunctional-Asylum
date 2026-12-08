using System;
using System.Collections.Generic;

namespace Asylum.Enemies
{
    public enum PatrolDirection { Forward = 0, Backward = 1, Same = 2, Vent = 3 }

    public static class PatrolWeights
    {
        public static float Evaluate(float baseWeight, PatrolDirection direction, float ventMultiplier, int aiLevel)
        {
            if(float.IsNaN(baseWeight) || float.IsInfinity(baseWeight) || baseWeight<=0) return 0;
            float level=Math.Max(0,aiLevel);
            float multiplier;
            switch(direction)
            {
                case PatrolDirection.Forward: multiplier=1+level/40f; break;
                case PatrolDirection.Vent: multiplier=Math.Max(0,ventMultiplier)*(1+level/20f); break;
                case PatrolDirection.Backward: multiplier=1+Math.Max(0,1-level/10f); break;
                case PatrolDirection.Same: multiplier=1; break;
                default: return 0;
            }
            float result=baseWeight*Math.Max(0,multiplier);
            return float.IsNaN(result)||float.IsInfinity(result) ? 0 : result;
        }
        public static int Choose(IReadOnlyList<float> weights, double sample)
        {
            double total=0;
            for(int i=0;i<weights.Count;i++) if(weights[i]>0&&!float.IsInfinity(weights[i])&&!float.IsNaN(weights[i])) total+=weights[i];
            if(total<=0) return -1;
            double roll=Math.Max(0,Math.Min(1,sample))*total;
            int last=-1;
            for(int i=0;i<weights.Count;i++)
            {
                if(weights[i]<=0||float.IsInfinity(weights[i])||float.IsNaN(weights[i])) continue;
                last=i; roll-=weights[i]; if(roll<0) return i;
            }
            return last;
        }
    }
}
