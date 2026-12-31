using UnityEngine;

namespace Haven
{
    // Atlas landmarks in unscaled pixels. All portraits share this one map.
    public static class Complexion
    {
        // Left/right pupil, eye line, lip seam.
        static readonly Vector4[] landmarks={
            new(118,271,87,260),new(505,656,94,262),new(887,1047,87,260),new(1270,1426,98,263),
            new(124,272,425,602),new(506,656,428,606),new(892,1043,419,588),new(1277,1431,421,597),
            new(120,286,775,941),new(500,663,761,930),new(886,1046,775,947),new(1275,1431,764,934)
        };
        // Mean cheek colour, in the player's gamma working space.
        static readonly Color32[] complexion={
            new(216,164,144,255),new(215,164,139,255),new(171,112,87,255),new(184,126,91,255),
            new(211,165,138,255),new(217,170,145,255),new(192,139,112,255),new(211,163,142,255),
            new(137,85,60,255),new(121,77,62,255),new(223,178,155,255),new(213,159,135,255)
        };
        // Measured vertical separation on each source mesh, in millimetres.
        static readonly byte[] mouth={
            67,64,60,67,65,61,51,68,71,61,61,66,69,63,52,70,
            68,57,63,74,67,64,63,70,67,61,61,67,68,61,63,67,
            66,67,61,71,66,63,60,70,67,63,57,69,71,63,64,62,
            68,62,71,67,65,70,63,70
        };
        public static int Mouth(int model)=>mouth[model<16?model-8:model-29];
        public static int Hair(int m)=>m switch{
            15 or 50 or 65 or 69 or 71 or 77 or 78 or 79=>0,
            9 or 10 or 13 or 38 or 39 or 42 or 43 or 46 or 47 or 54 or 55 or 58 or 62 or 63 or 70 or 74=>2,
            _=>1
        };
        internal static void Bind(Material material,int m){
            int index=m switch{
                9 or 38 or 42 or 46 or 54 or 74=>1,
                77=>2,
                13 or 80 or 81 or 82=>3,
                14 or 37 or 48 or 49 or 61 or 64 or 67=>4,
                43 or 47 or 55 or 63=>5,
                52 or 68 or 84=>6,
                44 or 76=>7,
                51 or 60=>8,
                15=>9,
                10 or 39 or 50 or 58 or 59 or 62 or 66 or 70 or 71 or 75 or 78=>10,
                45 or 69 or 73=>11,
                _=>0
            };
            bool young=m is 14 or 43 or 51 or 59 or 67 or 75;
            bool preserveMouth=m is 13 or 15 or 44 or 51 or 52 or 59 or 67;
            material.SetTexture("_Complexion",Resources.Load<Texture2D>("PortraitDetail"));
            material.SetVector("_Features",landmarks[index]);
            material.SetVector("_Cheek",(Color)complexion[index]);
            material.SetVector("_SkinFit",new Vector4(Mouth(m),Hair(m),young?.22f:.83f,preserveMouth?0:1));
        }
    }
}
