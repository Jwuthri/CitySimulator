using System.Collections.Generic;
using UnityEngine;
namespace Haven
{
    // Binary FIT2 values are shared with Tools/Maps/street_fit.py.
    internal enum StreetShell : byte { Original, Setback, Support, Overhead, Canopy }
    public sealed class MapFeature {
        public int type,tile,seed;
        public float height,minHeight,width;
        public Vector3[] points;
        public int[] triangles,rings;
        public string name;
        // Real businesses at street level, ordered along the frontage.
        internal string[] shops;
        // Bounds include rooftop equipment, awnings and projected balconies.
        public Bounds pickBounds;
        public MapFeature[] parts;
        // Published as one immutable reference for district workers and picking.
        internal volatile PhotoFacade photo;
        internal volatile ComparisonModel reviewModel;
        internal int frontage=-1;
        internal bool storefront,apartments,generated,fitted;
        internal List<Vector2>[] clearPaint;
        internal StreetShell streetShell;
        internal Vector3[] gantry;
    }
}
