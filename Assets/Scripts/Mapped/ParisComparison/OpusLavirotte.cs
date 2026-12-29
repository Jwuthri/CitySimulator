using UnityEngine;

namespace Haven
{
    public static partial class MappedArt
    {
        internal static void OpusLavirotte(Geo g, MapFeature f, int lod)
        {
            new OpusLav().Build(g, f, lod);
        }

        sealed class OpusLav
        {
            Vector3 O, R, N, U = Vector3.up;
            float Yaw;
            Geo G;

            Vector3 P(float x, float y, float d) { return O + R * x + U * y + N * d; }

            // Facade-facing quad: lower-left, upper-left, upper-right, lower-right.
            void FQ(float x0, float y0, float x1, float y1, float d, Color32 c)
            {
                G.Quad(P(x0, y0, d), P(x0, y1, d), P(x1, y1, d), P(x1, y0, d), c);
            }

            void B(float x, float y, float d, float sx, float sy, float sz, Color32 c)
            {
                G.Box(P(x, y, d), new Vector3(sx, sy, sz), c, Yaw);
            }

            // Semicircular arch band rendered as a ring of quads
            void Arch(float cx, float y, float r, float w, float d, Color32 c, int seg)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                    Vector3 o0 = P(cx + Mathf.Cos(a0) * r, y + Mathf.Sin(a0) * r, d);
                    Vector3 o1 = P(cx + Mathf.Cos(a1) * r, y + Mathf.Sin(a1) * r, d);
                    Vector3 i0 = P(cx + Mathf.Cos(a0) * (r - w), y + Mathf.Sin(a0) * (r - w), d);
                    Vector3 i1 = P(cx + Mathf.Cos(a1) * (r - w), y + Mathf.Sin(a1) * (r - w), d);
                    G.Quad(i0, o0, o1, i1, c);
                    G.Quad(o0, o0 - N * d, o1 - N * d, o1, c);
                }
            }

            // Arched opening fill (dark glass) with semicircular head
            void ArchWin(float cx, float y0, float w, float hRect, float d, Color32 glass, Color32 frame, int seg, bool mullion)
            {
                float r = w * 0.5f;
                FQ(cx - r, y0, cx + r, y0 + hRect, d, glass);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                    G.Tri(P(cx, y0 + hRect, d), P(cx + Mathf.Cos(a1) * r, y0 + hRect + Mathf.Sin(a1) * r, d),
                          P(cx + Mathf.Cos(a0) * r, y0 + hRect + Mathf.Sin(a0) * r, d), glass);
                }
                if (mullion)
                {
                    B(cx, y0 + hRect * 0.5f, d + 0.02f, 0.06f, hRect, 0.04f, frame);
                    B(cx, y0 + hRect * 0.62f, d + 0.02f, w, 0.05f, 0.04f, frame);
                }
            }

            void Win(float cx, float y0, float w, float h, float d, Color32 glass, Color32 frame, Color32 shutter, bool shut)
            {
                FQ(cx - w * 0.5f, y0, cx + w * 0.5f, y0 + h, d, shut ? shutter : glass);
                B(cx, y0 + h * 0.5f, d + 0.03f, 0.06f, h, 0.05f, frame);
                B(cx, y0 + h * 0.7f, d + 0.03f, w, 0.05f, 0.05f, frame);
                B(cx, y0 - 0.06f, d + 0.06f, w + 0.2f, 0.12f, 0.16f, frame);
            }

            void Railing(float x0, float x1, float y, float d, float h, Color32 c, int lod, bool curly)
            {
                B((x0 + x1) * 0.5f, y + h, d, x1 - x0, 0.05f, 0.05f, c);
                B((x0 + x1) * 0.5f, y + 0.08f, d, x1 - x0, 0.04f, 0.04f, c);
                if (lod == 2) { FQ(x0, y, x1, y + h, d, c); return; }
                float step = lod == 0 ? 0.13f : 0.3f;
                for (float x = x0; x <= x1 + 0.001f; x += step)
                    B(x, y + h * 0.5f, d, 0.025f, h, 0.025f, c);
                if (curly && lod == 0)
                {
                    for (float x = x0 + 0.4f; x < x1 - 0.2f; x += 0.8f)
                    {
                        for (int k = 0; k < 6; k++)
                        {
                            float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
                            G.Beam(P(x + Mathf.Cos(a0) * 0.18f, y + h * 0.5f + Mathf.Sin(a0) * 0.18f, d),
                                   P(x + Mathf.Cos(a1) * 0.18f, y + h * 0.5f + Mathf.Sin(a1) * 0.18f, d), 0.03f, c);
                        }
                    }
                }
            }

            void Balusters(float x0, float x1, float y, float d, Color32 c, int lod)
            {
                B((x0 + x1) * 0.5f, y + 0.95f, d, x1 - x0, 0.14f, 0.38f, c);
                B((x0 + x1) * 0.5f, y + 0.06f, d, x1 - x0, 0.12f, 0.34f, c);
                if (lod == 2) { FQ(x0, y, x1, y + 0.9f, d + 0.1f, c); return; }
                float step = lod == 0 ? 0.22f : 0.45f;
                for (float x = x0 + 0.1f; x < x1; x += step)
                {
                    G.Cylinder(P(x, y + 0.12f, d), 0.06f, 0.35f, c, lod == 0 ? 6 : 4, 0.09f);
                    G.Cylinder(P(x, y + 0.47f, d), 0.09f, 0.4f, c, lod == 0 ? 6 : 4, 0.05f);
                }
            }

            // Flowing Nouveau tendril: a sine-wave beam chain
            void Vine(float x0, float y0, float x1, float y1, float amp, float d, float wd, Color32 c, int segs)
            {
                Vector3 prev = P(x0, y0, d);
                for (int i = 1; i <= segs; i++)
                {
                    float t = (float)i / segs;
                    float x = Mathf.Lerp(x0, x1, t) + Mathf.Sin(t * Mathf.PI * 2f) * amp;
                    float y = Mathf.Lerp(y0, y1, t);
                    Vector3 cur = P(x, y, d + Mathf.Sin(t * Mathf.PI) * 0.12f);
                    G.Beam(prev, cur, wd, c);
                    prev = cur;
                }
            }

            void Wall(Vector3 a, Vector3 b, float y0, float y1, Color32 c)
            {
                G.Quad(a + U * y0, a + U * y1, b + U * y1, b + U * y0, c);
            }

            internal void Build(Geo g, MapFeature f, int lod)
            {
                G = g;
                Vector3 mid, nrm;
                PhotoFacade.Facing(f, 11, out mid, out nrm);
                mid.y = 0f;
                O = mid; N = nrm; R = Vector3.Cross(N, Vector3.up);
                Yaw = Mathf.Atan2(-R.z, R.x) * Mathf.Rad2Deg;
                float H = f.height;
                float W = 14.02f, hw = W * 0.5f;

                Color32 stone = Geo.C(0xC9B48C), stoneD = Geo.C(0xA48A62), ceramic = Geo.C(0x7A5A3A);
                Color32 ceramD = Geo.C(0x5E4530), brick = Geo.C(0x6E5A44), rust = Geo.C(0x9A6238);
                Color32 green = Geo.C(0x5E8A6A), glaze = Geo.C(0x8E9A5E), iron = Geo.C(0x1E2420);
                Color32 glass = Geo.C(0x2A3036), frame = Geo.C(0xEDEAE0), shutter = Geo.C(0xE8E4DA);
                Color32 slate = Geo.C(0x3E3C3E), slateL = Geo.C(0x4E4C50), wood = Geo.C(0x4A2E1C);
                Color32 white = Geo.C(0xE2DCCB), rear = Geo.C(0xD8CFBC), zinc = Geo.C(0x8C9094);
                Color32 chim = Geo.C(0xC46A4A), red = Geo.C(0xB8283A), leaf = Geo.C(0x3E6A34);

                // ---- Body: extrude actual footprint ----
                Vector3[] pts = f.points;
                int n = pts.Length;
                float eave = H - 6.5f; // mansard starts
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = pts[i], b = pts[(i + 1) % n];
                    if (i == 11) { Wall(a, b, 0f, eave, stoneD); continue; }
                    Wall(a, b, 0f, eave, rear);
                    // inferred courtyard window grid on rear walls
                    if (lod < 2)
                    {
                        Vector3 e = b - a; float len = e.magnitude;
                        if (len < 2f) continue;
                        Vector3 dir = e / len;
                        Vector3 on = Vector3.Cross(Vector3.up, dir).normalized;
                        Vector3 cross = Vector3.Cross(dir, Vector3.up);
                        Vector3 outn = Vector3.Dot(on, cross) > 0 ? on : on;
                        outn = -Vector3.Cross(dir, Vector3.up); // outward for CCW? use helper check
                        Vector3 m; Vector3 en;
                        PhotoFacade.Facing(f, i, out m, out en);
                        outn = en;
                        int cnt = Mathf.Max(1, (int)(len / 2.6f));
                        for (int fl = 0; fl < 6; fl++)
                        {
                            float y = 1.2f + fl * 3.1f;
                            if (y + 1.8f > eave) break;
                            for (int k = 0; k < cnt; k++)
                            {
                                float t = (k + 0.5f) / cnt * len;
                                Vector3 c0 = a + dir * (t - 0.5f) + outn * 0.03f;
                                Vector3 c1 = a + dir * (t + 0.5f) + outn * 0.03f;
                                g.Quad(c0 + U * y, c0 + U * (y + 1.8f), c1 + U * (y + 1.8f), c1 + U * y, glass);
                            }
                        }
                    }
                }
                // roof: mansard as inset cap + upper flat zinc
                g.SurveyCap(f, eave, slate, false);
                g.SurveyCap(f, H - 0.3f, zinc, false);
                Vector3 cen = Vector3.zero;
                for (int i = 0; i < n; i++) cen += pts[i];
                cen /= n;
                for (int i = 0; i < n; i++)
                {
                    if (i == 11) continue;
                    Vector3 a = pts[i], b = pts[(i + 1) % n];
                    Vector3 ai = Vector3.Lerp(a, cen, 0.08f), bi = Vector3.Lerp(b, cen, 0.08f);
                    g.Quad(a + U * eave, ai + U * (H - 0.3f), bi + U * (H - 0.3f), b + U * eave, slateL);
                }
                // chimney stacks
                for (int i = 0; i < n; i += 3)
                {
                    Vector3 p = Vector3.Lerp(pts[i], cen, 0.25f);
                    g.Box(p + U * (H + 0.6f), new Vector3(1.2f, 1.8f, 0.6f), white, Yaw);
                    for (int k = 0; k < 3; k++)
                        g.Cylinder(p + U * (H + 1.5f) + R * (k * 0.35f - 0.35f), 0.1f, 0.4f, chim, 6);
                }

                // ---- Street facade ----
                float sd = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
                int seg = (int)sd;
                // Ground floor (0-4.2) pale carved stone
                FQ(-hw, 0f, hw, 4.3f, 0.05f, stone);
                B(0f, 0.2f, 0.15f, W, 0.4f, 0.3f, stoneD);
                // Ground windows rhythm: left 3, door center-right, right window
                float[] gx = { -5.6f, -4.3f, -3.0f, 3.9f };
                for (int i = 0; i < gx.Length; i++)
                {
                    FQ(gx[i] - 0.5f, 0.7f, gx[i] + 0.5f, 3.2f, 0.07f, glass);
                    B(gx[i], 1.95f, 0.09f, 0.06f, 2.5f, 0.05f, frame);
                    for (float yy = 1.0f; yy < 3.1f; yy += 0.5f) B(gx[i], yy, 0.1f, 1f, 0.04f, 0.04f, iron);
                }
                FQ(5.0f, 0.5f, 6.3f, 3.6f, 0.07f, frame);
                // Entrance door: famous carved portal with wood door
                float dx = 1.3f;
                FQ(dx - 0.8f, 0f, dx + 0.8f, 3.2f, 0.12f, wood);
                Arch(dx, 3.2f, 0.95f, 0.25f, 0.3f, stoneD, seg);
                FQ(dx - 0.8f, 3.2f, dx + 0.8f, 3.55f, 0.12f, wood);
                if (lod < 2)
                {
                    for (int k = 0; k < 4; k++)
                        Vine(dx - 0.6f + k * 0.4f, 0.4f, dx - 0.6f + k * 0.4f, 3.4f, 0.08f, 0.16f, 0.04f, iron, 6);
                }
                // portal jamb sculptures (Adam & Eve, vines)
                for (int s = -1; s <= 1; s += 2)
                {
                    float jx = dx + s * 1.15f;
                    B(jx, 2.1f, 0.3f, 0.45f, 4.2f, 0.5f, stoneD);
                    if (lod < 2)
                    {
                        Vine(jx, 0.2f, jx + s * 0.3f, 5.2f, 0.25f, 0.55f, 0.16f, stone, lod == 0 ? 14 : 7);
                        Vine(jx - s * 0.2f, 1.5f, jx + s * 0.6f, 6.0f, 0.35f, 0.5f, 0.1f, stone, lod == 0 ? 12 : 6);
                    }
                    G.Cylinder(P(jx, 3.6f, 0.4f), 0.22f, 0.9f, stone, lod == 0 ? 8 : 5, 0.12f);
                }
                // vine crown over door
                if (lod < 2) Vine(dx - 1.4f, 4.4f, dx + 1.4f, 4.4f, 0.0f, 0.45f, 0.12f, stone, 10);
                B(dx, 4.7f, 0.45f, 1.1f, 0.9f, 0.4f, stoneD);

                // Floor 1 (4.3-7.3): arched windows with flower boxes, ornate stone
                FQ(-hw, 4.3f, hw, 7.6f, 0.05f, stone);
                float[] ax = { -5.0f, -2.6f, 1.0f, 4.6f };
                for (int i = 0; i < ax.Length; i++)
                {
                    ArchWin(ax[i], 4.6f, 1.3f, 1.6f, 0.07f, glass, frame, seg, true);
                    Arch(ax[i], 6.2f, 1.0f, 0.3f, 0.25f, stoneD, seg);
                    B(ax[i], 4.5f, 0.25f, 1.5f, 0.25f, 0.45f, stoneD);
                    if (lod < 2)
                        for (int k = 0; k < 5; k++)
                            G.Box(P(ax[i] - 0.5f + k * 0.25f, 4.8f, 0.4f), new Vector3(0.22f, 0.25f, 0.2f), k % 2 == 0 ? red : leaf, Yaw);
                    // carved bracket below
                    B(ax[i], 4.0f, 0.2f, 0.5f, 0.6f, 0.3f, stoneD);
                    if (lod < 2) Vine(ax[i] - 0.8f, 3.9f, ax[i] + 0.8f, 3.9f, 0f, 0.25f, 0.08f, stoneD, 6);
                }
                // stone balustrade balcony across floor 2
                B(0f, 7.55f, 0.4f, W, 0.3f, 0.8f, stone);
                Balusters(-hw + 0.3f, hw - 0.3f, 7.7f, 0.7f, white, lod);
                for (float x = -hw + 0.4f; x < hw; x += 2.6f) B(x, 8.25f, 0.7f, 0.35f, 1.1f, 0.4f, white);

                // Floors 2-4 (7.6-16.5): dark glazed ceramic/stoneware
                FQ(-hw, 7.6f, hw, 17.0f, 0.05f, ceramic);
                if (lod == 0)
                    for (float y = 8f; y < 17f; y += 0.35f) B(0f, y, 0.06f, W - 0.1f, 0.03f, 0.02f, ceramD);
                // left narrow pale column (white strip of adjacent window stack)
                FQ(-hw, 7.6f, -4.2f, 17.0f, 0.06f, stoneD);
                // Floor 2 windows: asymmetric
                float[] f2 = { -5.6f, -1.4f, 1.6f, 4.7f };
                for (int i = 0; i < f2.Length; i++)
                    Win(f2[i], 8.2f, 1.0f, 1.9f, 0.08f, glass, frame, shutter, false);
                FQ(-6.0f, 8.2f, -5.2f, 10.1f, 0.1f, Geo.C(0x8A3A2A)); // red curtain window
                // Floor 3: big curved cantilever balcony + oval window right
                Win(-5.6f, 11.3f, 1.0f, 1.9f, 0.08f, glass, frame, shutter, false);
                Railing(-6.4f, -4.8f, 11.0f, 0.5f, 0.9f, iron, lod, true);
                B(-5.6f, 10.95f, 0.3f, 1.8f, 0.15f, 0.6f, white);
                for (int i = 0; i < 3; i++) ArchWin(-1.9f + i * 1.3f, 11.3f, 0.9f, 1.4f, 0.08f, glass, frame, seg, true);
                // curved slab
                int cs = lod == 0 ? 10 : 5;
                for (int i = 0; i < cs; i++)
                {
                    float t0 = (float)i / cs, t1 = (float)(i + 1) / cs;
                    float x0 = Mathf.Lerp(-3.3f, 2.8f, t0), x1 = Mathf.Lerp(-3.3f, 2.8f, t1);
                    float d0 = 0.4f + Mathf.Sin(t0 * Mathf.PI) * 0.5f, d1 = 0.4f + Mathf.Sin(t1 * Mathf.PI) * 0.5f;
                    G.Quad(P(x0, 10.9f, d0), P(x0, 10.9f, 0f), P(x1, 10.9f, 0f), P(x1, 10.9f, d1), white);
                    G.Quad(P(x0, 10.7f, d0), P(x0, 10.9f, d0), P(x1, 10.9f, d1), P(x1, 10.7f, d1), white);
                    G.Quad(P(x1, 10.7f, d1), P(x1, 10.7f, 0f), P(x0, 10.7f, 0f), P(x0, 10.7f, d0), ceramD);
                    G.Beam(P(x0, 11.85f, d0), P(x1, 11.85f, d1), 0.05f, iron);
                    G.Beam(P(x0, 11.0f, d0), P(x1, 11.0f, d1), 0.04f, iron);
                    if (lod < 2) G.Beam(P(x0, 11.0f, d0), P(x0, 11.85f, d0), 0.03f, iron);
                    if (lod < 2) G.Box(P((x0 + x1) * 0.5f, 11.05f, (d0 + d1) * 0.5f - 0.1f), new Vector3(0.5f, 0.2f, 0.2f), i % 2 == 0 ? red : leaf, Yaw);
                }
                // big swooping arch over floor 3
                Arch(-0.4f, 11.6f, 3.4f, 0.45f, 0.35f, ceramD, seg + 4);
                // oval window bay on right with projecting corbel
                float ox = 4.7f;
                int os = lod == 0 ? 16 : 8;
                for (int i = 0; i < os; i++)
                {
                    float a0 = 2f * Mathf.PI * i / os, a1 = 2f * Mathf.PI * (i + 1) / os;
                    G.Tri(P(ox, 13.0f, 0.12f), P(ox + Mathf.Cos(a1) * 0.6f, 13.0f + Mathf.Sin(a1) * 1.1f, 0.12f),
                          P(ox + Mathf.Cos(a0) * 0.6f, 13.0f + Mathf.Sin(a0) * 1.1f, 0.12f), glass);
                    G.Beam(P(ox + Mathf.Cos(a0) * 0.68f, 13.0f + Mathf.Sin(a0) * 1.2f, 0.2f),
                           P(ox + Mathf.Cos(a1) * 0.68f, 13.0f + Mathf.Sin(a1) * 1.2f, 0.2f), 0.14f, frame);
                }
                B(ox, 11.4f, 0.4f, 2.2f, 0.9f, 0.8f, ceramD);
                if (lod < 2) { Vine(ox - 1.1f, 10.4f, ox + 1.1f, 11.2f, 0.2f, 0.7f, 0.12f, rust, 8); B(ox, 14.6f, 0.3f, 0.6f, 0.6f, 0.4f, rust); }
                // Floor 4: arcade loggia with green ceramic columns
                B(0f, 14.6f, 0.4f, W - 0.4f, 0.3f, 0.8f, ceramD);
                FQ(-6.2f, 15.0f, -4.6f, 16.9f, 0.08f, shutter);
                Arch(-5.4f, 16.9f, 0.9f, 0.2f, 0.25f, rust, seg);
                float[] lx = { -3.4f, -1.4f, 0.8f, 3.0f, 5.2f };
                for (int i = 0; i < lx.Length; i++)
                {
                    G.Cylinder(P(lx[i], 14.75f, 0.55f), 0.14f, 2.3f, green, lod == 0 ? 8 : 5);
                    if (i < lx.Length - 1)
                    {
                        float cx = (lx[i] + lx[i + 1]) * 0.5f, rr = (lx[i + 1] - lx[i]) * 0.5f;
                        FQ(lx[i], 15.1f, lx[i + 1], 17.0f, 0.1f, glass);
                        Arch(cx, 17.0f, rr + 0.1f, 0.3f, 0.6f, rust, seg);
                    }
                }
                Railing(-3.4f, 5.4f, 14.75f, 0.6f, 0.7f, green, lod, false);
                // Cornice / ceramic frieze to roof
                B(0f, 18.5f, 0.5f, W, 0.6f, 1.0f, rust);
                B(0f, 18.9f, 0.7f, W, 0.15f, 1.4f, ceramD);
                FQ(-hw, 17.0f, hw, 18.2f, 0.06f, ceramic);
                Railing(-hw + 0.3f, hw - 0.3f, 19.0f, 1.3f, 0.95f, iron, lod, true);

                // ---- Front mansard (19.5-26) ----
                float my0 = 19.0f, my1 = H - 0.3f;
                G.Quad(P(-hw, my0, 0f), P(-hw, my1, -2.2f), P(hw, my1, -2.2f), P(hw, my0, 0f), slate);
                // dormers with green sculpted crowns
                float[] dmx = { -5.2f, -2.6f, 0.2f, 2.9f, 5.4f };
                for (int i = 0; i < dmx.Length; i++)
                {
                    float x = dmx[i];
                    B(x, 20.6f, 0.0f, 1.6f, 3.0f, 1.0f, slateL);
                    FQ(x - 0.55f, 19.4f, x + 0.55f, 21.6f, 0.52f, shutter);
                    B(x - 0.75f, 20.6f, 0.4f, 0.22f, 3.0f, 0.3f, glaze);
                    B(x + 0.75f, 20.6f, 0.4f, 0.22f, 3.0f, 0.3f, glaze);
                    // crown sculpture: stacked green-ochre flame forms
                    G.Cylinder(P(x, 22.1f, 0.2f), 0.45f, 0.9f, glaze, lod == 0 ? 8 : 5, 0.15f);
                    G.Cylinder(P(x, 23.0f, 0.1f), 0.25f, 0.8f, green, lod == 0 ? 6 : 4, 0.05f);
                    if (lod < 2)
                    {
                        Vine(x - 0.9f, 22.0f, x - 0.3f, 23.4f, 0.15f, 0.25f, 0.1f, glaze, 6);
                        Vine(x + 0.9f, 22.0f, x + 0.3f, 23.4f, -0.15f, 0.25f, 0.1f, glaze, 6);
                    }
                }
                // upper tower block with small oeil-de-boeuf dormer (right-center)
                B(1.8f, H + 0.4f, -2.8f, 5.5f, 2.2f, 3.0f, slate);
                B(1.8f, H + 0.9f, -1.0f, 1.2f, 1.8f, 0.6f, stone);
                ArchWin(1.8f, H + 0.3f, 0.6f, 0.6f, -0.68f, glass, frame, 6, false);
                // left roof terrace with lattice & plants
                B(-4.5f, H + 0.3f, -3.0f, 3.5f, 0.6f, 2.0f, white);
                if (lod < 2)
                    for (int k = 0; k < 4; k++) G.Cylinder(P(-5.8f + k * 0.9f, H, -2.0f), 0.3f, 0.9f, leaf, 5, 0.5f);

                // side party-wall caps & downpipe
                B(-hw - 0.1f, H * 0.5f, 0.1f, 0.25f, H, 0.3f, stoneD);
                B(hw + 0.1f, H * 0.5f, 0.1f, 0.25f, H, 0.3f, stoneD);
                G.Cylinder(P(hw - 0.15f, 4.3f, 0.12f), 0.06f, 14.5f, zinc, 5);
                // house number plaque
                B(-0.1f, 3.0f, 0.1f, 0.3f, 0.2f, 0.04f, Geo.C(0x1A2A6A));
            }
        }
    }
}
