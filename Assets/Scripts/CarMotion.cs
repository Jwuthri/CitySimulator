using UnityEngine;

namespace Haven
{
    public static class CarMotion
    {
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
