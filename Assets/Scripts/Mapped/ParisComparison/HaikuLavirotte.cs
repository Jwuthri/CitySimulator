using UnityEngine;

namespace Haven
{
    public static partial class MappedArt
    {
        internal static void HaikuLavirotte(Geo g, MapFeature f, int lod)
        {
            HaikuLavotteBuilder.Build(g, f, lod);
        }
    }

    internal static class HaikuLavotteBuilder
    {
        // Palette sampled from the photograph
        static readonly int StoneBase = 0xB9A489;
        static readonly int StoneMid = 0x8C7460;
        static readonly int StoneDark = 0x4E4238;
        static readonly int StoneWarm = 0xA07E5C;
        static readonly int Trim = 0xE6DCCB;
        static readonly int Roof = 0x3E4448;
        static readonly int Iron = 0x2A2F2C;
        static readonly int Verdigris = 0x5E8A78;
        static readonly int Glass = 0x6F8794;
        static readonly int Wood = 0x5A3A26;
        static readonly int Flower = 0xB0303A;
        static readonly int Leaf = 0x4F7A3A;

        public static void Build(Geo g, MapFeature f, int lod)
        {
            Vector3 mid;
            Vector3 normal;
            PhotoFacade.Facing(f, 11, out mid, out normal);
            mid.y = 0f;
            Vector3 right = Vector3.Cross(normal, Vector3.up).normalized;
            Vector3 origin = mid;

            float H = f.height;
            float streetW = 14.02f;
            int seg = lod == 0 ? 3 : (lod == 1 ? 2 : 1);

            // Base body: the actual surveyed footprint extruded
            BuildBody(g, f, lod);

            // Stone plinth/ground floor with arches (height 0..5)
            BuildGroundFloor(g, origin, right, normal, streetW, lod);

            // Principal floors with bays, columns and balconies
            BuildUpperFloors(g, origin, right, normal, streetW, H, lod);

            // Top attic, mansard, dormers and roof terrace
            BuildRoof(g, f, origin, right, normal, streetW, H, lod);

            // Entrance portal and ironwork
            BuildEntrance(g, origin, right, normal, streetW, lod);

            // Floral window boxes and carved ornament
            if (lod < 2)
                BuildOrnament(g, origin, right, normal, streetW, H, lod);

            // Rear wing and side wall articulation
            BuildRearWing(g, f, lod);
        }

        static Vector3 P(Vector3 o, Vector3 right, Vector3 normal, float x, float y, float d)
        {
            return o + right * x + Vector3.up * y + normal * d;
        }

        static void BuildBody(Geo g, MapFeature f, int lod)
        {
            Vector3[] pts = f.points;
            int n = pts.Length;
            float H = f.height;

            // Walls of the extruded concave ring
            for (int i = 0; i < n; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[(i + 1) % n];
                Color32 c = (i % 2 == 0) ? Geo.C(StoneBase) : Geo.C(StoneMid);
                Vector3 a1 = new Vector3(a.x, H * 0.35f, a.z);
                Vector3 b1 = new Vector3(b.x, H * 0.35f, b.z);
                Vector3 at = new Vector3(a.x, H, a.z);
                Vector3 bt = new Vector3(b.x, H, b.z);
                g.Quad(a, b, b1, a1, c);
                if (lod < 2)
                    g.Quad(a1, b1, bt, at, c);
                else
                    g.Quad(a, b, bt, at, c);
            }

            // Solid floor plate cap for the base volume
            g.SurveyCap(f, 0.01f, Geo.C(StoneDark), true);
            g.SurveyCap(f, H * 0.35f, Geo.C(StoneMid), false);
        }

        static void BuildGroundFloor(Geo g, Vector3 o, Vector3 right, Vector3 normal, float w, int lod)
        {
            float half = w * 0.5f;
            float d = 0.35f;

            // Ground-level stone band
            g.Box(P(o, right, normal, 0, 2.5f, d), new Vector3(w, 5f, 0.7f), Geo.C(StoneWarm), Yaw(right));

            // Four arches with carved stone surrounds
            float[] archX = { -half * 0.78f, -half * 0.26f, half * 0.26f, half * 0.78f };
            for (int i = 0; i < archX.Length; i++)
            {
                float x = archX[i];
                if (i == 1) continue; // entrance is centred between arches 1 and 2
                g.Box(P(o, right, normal, x, 2.2f, d + 0.1f), new Vector3(2.2f, 3.6f, 0.4f), Geo.C(Glass), Yaw(right));
                g.Box(P(o, right, normal, x, 4.1f, d + 0.25f), new Vector3(2.8f, 0.35f, 0.5f), Geo.C(Trim), Yaw(right));
                g.Box(P(o, right, normal, x, 0.25f, d + 0.25f), new Vector3(2.8f, 0.5f, 0.5f), Geo.C(StoneDark), Yaw(right));
                g.Box(P(o, right, normal, x, 5.3f, d + 0.15f), new Vector3(2.2f, 0.25f, 0.4f), Geo.C(StoneWarm), Yaw(right));
            }

            // Ground-floor plinth ledge
            g.Box(P(o, right, normal, 0, 5.2f, d + 0.5f), new Vector3(w * 0.96f, 0.5f, 0.8f), Geo.C(Trim), Yaw(right));
        }

        static void BuildUpperFloors(Geo g, Vector3 o, Vector3 right, Vector3 normal, float w, float H, int lod)
        {
            float half = w * 0.5f;
            float d = 0.8f;

            // Projecting central bay (curved mass approximated with stacked boxes)
            int steps = lod == 0 ? 6 : (lod == 1 ? 4 : 2);
            for (int s = 0; s < steps; s++)
            {
                float t = (float)s / (steps - 1);
                float bulge = Mathf.Sin(t * Mathf.PI) * 0.9f;
                float y0 = 5.5f + s * ((H - 5.5f) / steps);
                float hh = (H - 5.5f) / steps;
                g.Box(P(o, right, normal, 0, y0 + hh * 0.5f, d + bulge * 0.5f),
                      new Vector3(w * 0.42f, hh * 1.02f, 0.9f + bulge), Geo.C(StoneMid), Yaw(right));
            }

            // Asymmetric window rhythm per floor
            int[] floorsRows = { 1, 2, 3, 4 };
            for (int fi = 0; fi < floorsRows.Length; fi++)
            {
                float y = 6.5f + fi * 4.6f;
                float[] xs = fi % 2 == 0
                    ? new float[] { -half * 0.82f, -half * 0.5f, half * 0.52f, half * 0.82f }
                    : new float[] { -half * 0.8f, half * 0.04f, half * 0.6f };
                for (int k = 0; k < xs.Length; k++)
                {
                    bool narrow = (k + fi) % 2 == 0;
                    float ww = narrow ? 1.2f : 1.8f;
                    float hh = 2.4f;
                    g.Box(P(o, right, normal, xs[k], y + hh * 0.5f, d - 0.05f),
                          new Vector3(ww, hh, 0.25f), Geo.C(Glass), Yaw(right));
                    g.Box(P(o, right, normal, xs[k], y + hh + 0.15f, d + 0.05f),
                          new Vector3(ww + 0.3f, 0.2f, 0.35f), Geo.C(Trim), Yaw(right));
                    g.Box(P(o, right, normal, xs[k], y - 0.15f, d + 0.12f),
                          new Vector3(ww + 0.4f, 0.2f, 0.4f), Geo.C(StoneWarm), Yaw(right));
                }

                // Curved balcony on floor 2 and 3
                if (fi == 1 || fi == 2)
                {
                    float by = y - 0.4f;
                    g.Box(P(o, right, normal, 0, by, d + 1.2f), new Vector3(w * 0.5f, 0.25f, 1.8f), Geo.C(Iron), Yaw(right));
                    for (int r = 0; r < 6; r++)
                    {
                        float rx = -w * 0.22f + r * (w * 0.44f / 5f);
                        g.Box(P(o, right, normal, rx, by + 0.6f, d + 2.0f), new Vector3(0.08f, 1.2f, 0.08f), Geo.C(Iron), Yaw(right));
                    }
                    g.Box(P(o, right, normal, 0, by + 1.25f, d + 2.0f), new Vector3(w * 0.5f, 0.08f, 0.08f), Geo.C(Iron), Yaw(right));
                }
            }

            // Columns with verdigris capitals on the upper bay
            for (int c = 0; c < 4; c++)
            {
                float cx = -w * 0.2f + c * (w * 0.4f / 3f);
                g.Cylinder(P(o, right, normal, cx, 18.5f, d + 0.5f), 0.22f, 2.8f, Geo.C(Verdigris), lod == 0 ? 10 : 6);
            }
        }

        static void BuildRoof(Geo g, MapFeature f, Vector3 o, Vector3 right, Vector3 normal, float w, float H, int lod)
        {
            float half = w * 0.5f;
            float roofBase = H;
            float slope = 4.5f;

            // Mansard: tapered slab on the street face
            Vector3 l0 = P(o, right, normal, -half, roofBase, 0.2f);
            Vector3 r0 = P(o, right, normal, half, roofBase, 0.2f);
            Vector3 l1 = P(o, right, normal, -half * 0.9f, roofBase + slope, -1.2f);
            Vector3 r1 = P(o, right, normal, half * 0.9f, roofBase + slope, -1.2f);
            Vector3 l0b = P(o, right, normal, -half, roofBase, -2.0f);
            Vector3 r0b = P(o, right, normal, half, roofBase, -2.0f);
            g.Quad(l0, r0, r1, l1, Geo.C(Roof));
            g.Quad(l0b, r0b, r0, l0, Geo.C(Roof));
            g.Quad(l0b, l0, l1, P(o, right, normal, -half * 0.9f, roofBase + slope, -1.2f), Geo.C(Roof));
            g.Quad(r0, r0b, P(o, right, normal, half * 0.9f, roofBase + slope, -1.2f), r1, Geo.C(Roof));

            // Dormers with rounded caps
            float[] dx = { -half * 0.6f, -half * 0.1f, half * 0.4f };
            for (int i = 0; i < dx.Length; i++)
            {
                g.Box(P(o, right, normal, dx[i], roofBase + 2.0f, 0.1f), new Vector3(1.4f, 2.0f, 1.2f), Geo.C(StoneBase), Yaw(right));
                g.Box(P(o, right, normal, dx[i], roofBase + 3.2f, 0.1f), new Vector3(1.8f, 0.3f, 1.5f), Geo.C(Roof), Yaw(right));
                if (lod < 2)
                    g.Cylinder(P(o, right, normal, dx[i], roofBase + 3.4f, 0.1f), 0.5f, 0.4f, Geo.C(Roof), 8);
            }

            // Sculpted caryatid-like finials
            for (int i = 0; i < 5; i++)
            {
                float x = -half * 0.85f + i * (half * 1.7f / 4f);
                g.Cylinder(P(o, right, normal, x, roofBase + 0.8f, 0.4f), 0.18f, 1.6f, Geo.C(Verdigris), 6, 0.1f);
            }

            // Roof terrace parapet and planters
            g.Box(P(o, right, normal, 0, roofBase + 0.5f, -1.8f), new Vector3(w * 0.9f, 0.6f, 0.25f), Geo.C(Trim), Yaw(right));
            g.Box(P(o, right, normal, -half * 0.4f, roofBase + 0.9f, -1.8f), new Vector3(1.2f, 0.4f, 0.8f), Geo.C(Leaf), Yaw(right));

            // Chimneys
            g.Box(P(o, right, normal, -half * 0.7f, roofBase + 3.5f, -2.5f), new Vector3(0.6f, 2.2f, 0.6f), Geo.C(StoneDark), Yaw(right));
            g.Box(P(o, right, normal, half * 0.6f, roofBase + 3.5f, -2.5f), new Vector3(0.6f, 2.2f, 0.6f), Geo.C(StoneDark), Yaw(right));
        }

        static void BuildEntrance(Geo g, Vector3 o, Vector3 right, Vector3 normal, float w, int lod)
        {
            float d = 0.6f;
            // Portal surround
            g.Box(P(o, right, normal, 0, 2.5f, d + 0.3f), new Vector3(2.6f, 5.0f, 0.6f), Geo.C(StoneWarm), Yaw(right));
            // Carved arch head (stacked slabs)
            g.Box(P(o, right, normal, 0, 5.2f, d + 0.35f), new Vector3(3.0f, 0.5f, 0.7f), Geo.C(StoneBase), Yaw(right));
            // Wooden door with ironwork tracery
            g.Box(P(o, right, normal, 0, 1.6f, d + 0.1f), new Vector3(2.0f, 3.2f, 0.3f), Geo.C(Wood), Yaw(right));
            for (int i = 0; i < 4; i++)
            {
                float y = 0.8f + i * 0.9f;
                g.Box(P(o, right, normal, 0, y, d + 0.28f), new Vector3(1.6f, 0.08f, 0.08f), Geo.C(Iron), Yaw(right));
            }
            // Iron grille side posts
            g.Box(P(o, right, normal, -1.3f, 2.0f, d + 0.25f), new Vector3(0.1f, 4.0f, 0.1f), Geo.C(Iron), Yaw(right));
            g.Box(P(o, right, normal, 1.3f, 2.0f, d + 0.25f), new Vector3(0.1f, 4.0f, 0.1f), Geo.C(Iron), Yaw(right));
            // Lantern
            g.Cylinder(P(o, right, normal, 0, 4.2f, d + 1.0f), 0.2f, 0.6f, Geo.C(Iron), 6);
        }

        static void BuildOrnament(Geo g, Vector3 o, Vector3 right, Vector3 normal, float w, float H, int lod)
        {
            float half = w * 0.5f;
            // Floral window boxes at ground floor
            float[] xs = { -half * 0.78f, -half * 0.26f, half * 0.26f, half * 0.78f };
            for (int i = 0; i < xs.Length; i++)
            {
                if (i == 1) continue;
                g.Box(P(o, right, normal, xs[i], 4.0f, 1.2f), new Vector3(2.2f, 0.35f, 0.5f), Geo.C(StoneDark), Yaw(right));
                g.Box(P(o, right, normal, xs[i], 4.4f, 1.25f), new Vector3(2.0f, 0.5f, 0.45f), Geo.C(Flower), Yaw(right));
                g.Box(P(o, right, normal, xs[i] + 0.4f, 4.8f, 1.3f), new Vector3(0.6f, 0.35f, 0.4f), Geo.C(Leaf), Yaw(right));
            }
            // Wrought vine tendrils on the upper bay
            if (lod == 0)
            {
                for (int k = 0; k < 6; k++)
                {
                    float x = -half * 0.3f + k * 0.12f;
                    g.Beam(P(o, right, normal, x, 6.0f + k * 0.8f, 1.8f),
                           P(o, right, normal, x + 0.25f, 6.6f + k * 0.8f, 2.1f), 0.06f, Geo.C(Iron));
                }
            }
            // Mosaic colour band near the cornice
            g.Box(P(o, right, normal, 0, H - 0.8f, 0.9f), new Vector3(w * 0.95f, 0.35f, 0.3f), Geo.C(Verdigris), Yaw(right));
        }

        static void BuildRearWing(Geo g, MapFeature f, int lod)
        {
            Vector3[] pts = f.points;
            if (pts.Length < 4) return;
            // Rear courtyard volume inferred from back edge of the footprint
            Vector3 c = Vector3.zero;
            for (int i = 0; i < pts.Length; i++) c += pts[i];
            c /= pts.Length;
            float wingH = f.height * 0.55f;
            g.Box(new Vector3(c.x, wingH * 0.5f, c.z), new Vector3(4.0f, wingH, 4.0f), Geo.C(StoneDark), 0f);
            if (lod < 2)
                g.Box(new Vector3(c.x, wingH + 0.8f, c.z), new Vector3(4.4f, 0.4f, 4.4f), Geo.C(Roof), 0f);
        }

        static float Yaw(Vector3 right)
        {
            return Mathf.Atan2(-right.z, right.x) * Mathf.Rad2Deg;
        }
    }
}
