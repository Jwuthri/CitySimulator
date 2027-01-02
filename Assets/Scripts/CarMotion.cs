using UnityEngine;

namespace Haven
{
    public static class CarMotion
    {
        public static readonly Vector2[] Axles={
            new(-1.30f,1.13f),new(-1.39f,1.20f),new(-1.26f,1.36f),new(-1.38f,1.32f),
            new(-1.23f,1.27f),new(-1.30f,1.43f),new(-1.25f,1.75f),new(-1.66f,1.80f)
        };
        internal static readonly float[] TrackHalf={.70f,.744f,.677f,.73f,.689f,.711f,.78f,.732f};
        static readonly float[] radii={.319f,.36f,.344f,.406f,.35f,.358f,.368f,.347f};
        public static float Radius(int model)=>radii[model];
        // Route progress is signed during manoeuvres. A stopped vehicle
        // retains its wheel angle, independent of simulation and frame rates.
        public static Vector4 State(int model,float meters,bool braking,float steer=0){
            float angle=meters/radii[model];
            return new Vector4(Mathf.Cos(angle),Mathf.Sin(angle),braking?1:0,steer-1);
        }
    }
}
