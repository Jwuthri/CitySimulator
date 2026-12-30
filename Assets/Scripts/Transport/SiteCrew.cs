using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        // Animated on city time in the existing culled, batched frontage mesh.
        // The signal changes from a two-handed halt to a one-arm hoist cue.
        internal static void SignalCrew(Geo g,float phase,int stage){
            var navy=C(0x254157);var boots=C(0x302a2a);var safety=C(0xfb6b1e);
            var stripe=C(0xf6ecac);var skin=C(0xb8754d);var hat=C(0xffc525);
            float beat=Sin(phase*1.6f);
            float shift=.035f*Sin(phase*.7f);
            var hip=new Vector3(shift,.89f,0);
            var shoulder=hip+new Vector3(shift,.49f,.025f);
            g.Beam(hip,shoulder,.37f,safety);
            g.Box(shift,1.01f,.015f,.39f,.065f,.39f,stripe);
            g.Box(shift*2,1.33f,.025f,.45f,.11f,.36f,navy);
            var head=shoulder+Vector3.up*.17f+Vector3.forward*.03f;
            g.Cylinder(head-Vector3.up*.125f,.117f,.245f,skin,9);
            g.Cylinder(head+Vector3.up*.07f,.164f,.04f,hat,10);
            g.Cylinder(head+Vector3.up*.11f,.142f,.091f,hat,10,.103f);
            for(int side=-1;side<=1;side+=2){
                var foot=new Vector3(side*.165f,.093f,side*.085f);
                var knee=foot+new Vector3(-side*.026f,.406f,.044f);
                g.Box(foot+Vector3.forward*.04f,new Vector3(.15f,.16f,.28f),boots);
                g.Beam(foot,knee,.135f,navy);
                g.Beam(knee,hip+Vector3.right*(side*.085f),.166f,navy);
                g.Box(shift*2+.107f*side,1.247f,-.179f,.053f,.294f,.027f,stripe);
                var root=shoulder+Vector3.right*(.2f*side);
                bool raised=stage==0||side>0;
                float angle=raised?.36f+.34f*beat:-1.24f;
                var elbow=root+new Vector3(side*.82f*Cos(angle),Sin(angle),.572f*Cos(angle))*.294f;
                float lift=raised?.4f+beat*.39f:2.47f;
                var hand=elbow+new Vector3(-side*Sin(lift)*.6f,Cos(lift),Sin(lift)*.8f)*.29f;
                g.Beam(root,elbow,.119f,navy);
                g.Beam(elbow,hand,.093f,skin);
                g.Box(hand,new Vector3(.12f,.155f,.098f),stripe);
            }
        }
    }
}
