using UnityEngine;
namespace Haven
{
    public sealed class MapFeature {
        public int type,tile,seed;
        public Kind useKind;
        public byte useDesign,useSource,specialUse;
        internal byte useScore,useLevel;
        public float height,minHeight,width;
        public Vector3[] points;
        public int[] triangles,rings;
        public MapFeature[] parts;
        internal int ordinal;
        internal RebuildSite site;
        public Bounds pickBounds;
        public string name;
    }
}
