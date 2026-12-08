using System;
using Asylum.Enemies;

public static class PatrolWeightChecks
{
    static int count;
    static void Check(bool value,string message) { if(!value) throw new Exception(message); count++; }
    public static void Main()
    {
        Check(PatrolWeights.Choose(new float[]{0,0},.5)==-1,"No valid edges must remain unselected");
        Check(PatrolWeights.Choose(new float[]{0,1,0},0)==1,"Zero-weight edge selected at lower boundary");
        Check(PatrolWeights.Choose(new float[]{0,1,0},1)==1,"Zero-weight edge selected at upper boundary");
        Check(PatrolWeights.Choose(new float[]{float.NaN,-1,float.PositiveInfinity,2},.1)==3,"Invalid weights must not poison selection");
        foreach(PatrolDirection direction in Enum.GetValues<PatrolDirection>())
        {
            Check(PatrolWeights.Evaluate(0,direction,2,12)==0,"Difficulty unlocked a zero-weight edge: "+direction);
            Check(PatrolWeights.Evaluate(float.NaN,direction,1,10)==0,"NaN base weight accepted");
            Check(PatrolWeights.Evaluate(float.PositiveInfinity,direction,1,10)==0,"Infinite base weight accepted");
        }
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,0)==10,"Level 0 F multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,5)==11.25f,"Fractional level 5 F multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,10)==12.5f,"Level 10 F multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,12)==13,"Commander boost must affect F");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,20)==15,"Level 20 F multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,22)==15.5f,"Level 20 plus Commander F multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,0)==10,"Level 0 V multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,5)==12.5f,"Fractional level 5 V multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,10)==15,"Level 10 V multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,12)==16,"Commander boost must affect V");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,20)==20,"Level 20 V multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,22)==21,"Level 20 plus Commander V multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Backward,1,0)==20,"Level 0 B multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Backward,1,5)==15,"Fractional level 5 B multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Backward,1,10)==10,"Level 10 B multiplier");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Backward,1,12)==10,"B multiplier must stop decreasing at level 10");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Backward,1,20)==10,"Level 20 B lower bound");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Same,2,12)==10,"S must remain unchanged");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Vent,2,10)==30,"Species ventWeight must multiply V exactly once");
        Check(PatrolWeights.Evaluate(3,PatrolDirection.Vent,0,12)==0,"Vent preference zero must disable vent entries");
        Check(PatrolWeights.Evaluate(3,PatrolDirection.Vent,-1,12)==0,"Negative vent preference must not create positive weights");
        Check(PatrolWeights.Evaluate(3,PatrolDirection.Vent,float.NaN,12)==0,"Invalid vent preference accepted");
        Check(PatrolWeights.Evaluate(3,PatrolDirection.Forward,float.NaN,10)==3.75f,"Irrelevant vent preference affected F");
        Check(PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,-5)==10,"Invalid negative AI level must be treated as zero");
        Check(PatrolWeights.Evaluate(10,(PatrolDirection)99,1,10)==0,"Unknown direction accepted");
        var random=new Random(42); var hits=new int[3];
        for(int i=0;i<100000;i++) hits[PatrolWeights.Choose(new float[]{5,3,2},random.NextDouble())]++;
        Check(Math.Abs(hits[0]/100000.0-.5)<.01,"50% branch distribution drift");
        Check(Math.Abs(hits[1]/100000.0-.3)<.01,"30% branch distribution drift");
        Check(Math.Abs(hits[2]/100000.0-.2)<.01,"20% branch distribution drift");
        foreach(int level in new[]{0,10,12})
        {
            var weights=new[]{PatrolWeights.Evaluate(10,PatrolDirection.Forward,1,level),PatrolWeights.Evaluate(10,PatrolDirection.Vent,1,level),PatrolWeights.Evaluate(10,PatrolDirection.Backward,1,level),PatrolWeights.Evaluate(10,PatrolDirection.Same,1,level)};
            var expected=level==0 ? new[]{.2,.2,.4,.2} : level==10 ? new[]{12.5/47.5,15/47.5,10/47.5,10/47.5} : new[]{13/49.0,16/49.0,10/49.0,10/49.0};
            var samples=new int[4];
            for(int i=0;i<100000;i++) samples[PatrolWeights.Choose(weights,random.NextDouble())]++;
            for(int i=0;i<4;i++) Check(Math.Abs(samples[i]/100000.0-expected[i])<.01,"Level "+level+" weighted selection distribution drift");
        }
        Console.WriteLine("PASS "+count+" patrol weight checks, including 400000 seeded selections.");
    }
}
