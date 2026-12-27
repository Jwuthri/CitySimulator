using UnityEngine;
namespace Haven
{
    public sealed class MapFeature {
        public int type,tile,seed;
        public float height,minHeight,width;
        public Vector3[] points;
        public int[] triangles,rings;
        public string name;
        // Bounds include rooftop equipment, awnings and projected balconies.
        public Bounds pickBounds;
        public MapFeature[] parts;
        internal int frontage=-1;
        internal bool storefront,apartments;
    }
}
