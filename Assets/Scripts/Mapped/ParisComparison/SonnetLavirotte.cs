using UnityEngine;

namespace Haven
{
    public static partial class MappedArt
    {
        internal static void SonnetLavirotte(Geo g, MapFeature f, int lod)
        {
            var S = new SonnetLavirotteBuilder(g, f, lod);
            S.Build();
        }

        private sealed class SonnetLavirotteBuilder
        {
            Geo g; MapFeature f; int lod;
            Vector3 bc, right, n;
            float yaw;
            Color32 stone, stoneD, brick, brickD, green, greenD, iron, white, roof, roofD, glass, wood, gold, flower, red, cream, shade;

            public SonnetLavirotteBuilder(Geo geo, MapFeature feat, int l) { g = geo; f = feat; lod = l; }

            Vector3 P(float x, float y, float d) { return bc + right * x + Vector3.up * y + n * d; }

            void Bx(float x, float y, float d, float w, float h, float t, Color32 c)
            {
                g.Box(P(x, y, d), new Vector3(w, h, t), c, yaw);
            }

            void FQuad(float x0, float y0, float x1, float y1, float d, Color32 c)
            {
                g.Quad(P(x0, y0, d), P(x0, y1, d), P(x1, y1, d), P(x1, y0, d), c);
            }

            public void Build()
            {
                Vector3 mid, normal;
                PhotoFacade.Facing(f, 11, out mid, out normal);
                mid.y = 0; bc = mid; n = normal;
                right = Vector3.Cross(normal, Vector3.up);
                yaw = Mathf.Atan2(-right.z, right.x) * Mathf.Rad2Deg;

                stone = Geo.C(0xC9B58F); stoneD = Geo.C(0x9A8461);
                brick = Geo.C(0x7A5A3E); brickD = Geo.C(0x4E3A2A);
                green = Geo.C(0x3F7F6A); greenD = Geo.C(0x2E5A4C);
                iron = Geo.C(0x1E2420); white = Geo.C(0xEFEBE0);
                roof = Geo.C(0x3A3835); roofD = Geo.C(0x2A2826);
                glass = Geo.C(0x555F66); wood = Geo.C(0x4A2E1A);
                gold = Geo.C(0xB08A3A); flower = Geo.C(0xD33A4A);
                red = Geo.C(0x8E2A2A); cream = Geo.C(0xE6DCC3); shade = Geo.C(0x6B5A44);

                Walls();
                Facade();
                Roof();
            }

            void Walls()
            {
                int cnt = f.points.Length;
                Color32 wc = Geo.C(0xBDAE8E);
                float h = f.height;
                for (int i = 0; i < cnt; i++)
                {
                    if (i == 11) continue;
                    Vector3 a = f.points[i], b = f.points[(i + 1) % cnt];
                    Vector3 a2 = a + Vector3.up * 22f, b2 = b + Vector3.up * 22f;
                    g.Quad(a, a2, b2, b, wc);
                    // windows rhythm on side walls
                    if (lod < 2)
                    {
                        Vector3 d = b - a; float L = d.magnitude;
                        if (L < 1f) continue;
                        Vector3 dir = d / L;
                        Vector3 outn = Vector3.Cross(dir, Vector3.up);
                        int k = Mathf.FloorToInt(L / 2.2f);
                        for (int j = 0; j < k; j++)
                        {
                            float t = (j + 0.5f) * L / k;
                            for (int fl = 0; fl < 6; fl++)
                            {
                                Vector3 c = a + dir * t + Vector3.up * (3f + fl * 3.3f) + outn * 0.05f;
                                float yw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                                g.Box(c, new Vector3(1f, 1.7f, 0.1f), glass, yw);
                            }
                        }
                    }
                }
                g.SurveyCap(f, 22f, roofD, false);
                g.SurveyCap(f, 0.02f, stoneD, true);
            }

            void Facade()
            {
                float W = 14.02f, hw = W * 0.5f;
                // Front wall main plane (below roof zone), stepped by band
                // Ground floor stone
                Bx(0, 2.6f, 0.1f, W, 5.2f, 0.4f, stone);
                // Upper brick body
                Bx(0, 10.2f, 0.0f, W, 10.2f, 0.4f, brick);
                // Brick courses
                if (lod == 0)
                    for (int i = 0; i < 20; i++)
                        Bx(0, 5.5f + i * 0.5f, 0.22f, W - 0.2f, 0.06f, 0.06f, brickD);

                // Ground floor: arches, windows, door
                float[] gx = { -5.2f, -1.9f, 1.6f, 5.0f };
                for (int i = 0; i < 4; i++)
                {
                    float x = gx[i];
                    Bx(x, 3.9f, 0.3f, 2.2f, 1.9f, 0.3f, glass);
                    Arch(x, 4.85f, 1.2f, 0.35f, 0.4f, stoneD);
                    Bx(x, 3.0f, 0.5f, 2.2f, 0.25f, 0.5f, stoneD);
                    Flowers(x, 3.25f, 0.8f, 1.8f);
                    Bx(x - 1.25f, 3.9f, 0.45f, 0.3f, 2.3f, 0.4f, stone);
                }
                for (int i = 0; i < 4; i++)
                    Bx(gx[i], 1.5f, 0.3f, 1.8f, 1.8f, 0.2f, i == 0 ? glass : Geo.C(0x7A6E5A));
                Bx(5.4f, 1.6f, 0.35f, 1.6f, 2.6f, 0.15f, Geo.C(0xAFB5B0));

                // Entrance door (right of centre)
                Bx(1.4f, 1.9f, 0.45f, 2.2f, 3.6f, 0.3f, wood);
                Arch(1.4f, 3.7f, 1.1f, 0.4f, 0.5f, wood);
                for (int i = 0; i < 5; i++)
                    g.Beam(P(0.6f + i * 0.4f, 0.4f, 0.65f), P(0.6f + i * 0.4f, 3.8f, 0.65f), 0.05f, iron);
                // Flowing door surround
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 8; i++)
                    {
                        float y = 0.3f + i * 0.55f;
                        float x = 1.4f + s * (1.35f + 0.15f * Mathf.Sin(i * 1.1f));
                        Bx(x, y, 0.65f, 0.35f, 0.6f, 0.45f, i % 2 == 0 ? stoneD : stone);
                    }

                // Stone balustrade balcony at first floor top (y~5.4)
                Bx(0, 5.35f, 0.7f, W, 0.3f, 1.2f, stone);
                for (int i = 0; i < 28; i++)
                {
                    float x = -hw + 0.3f + i * (W - 0.6f) / 27f;
                    Bx(x, 5.95f, 1.2f, 0.18f, 0.8f, 0.18f, cream);
                }
                Bx(0, 6.4f, 1.2f, W, 0.15f, 0.3f, stone);

                // Second/third floor windows (asymmetric)
                float[] wx = { -5.2f, -0.9f, 2.2f, 5.0f };
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 0 ? -5.2f : (i == 1 ? -1.0f : (i == 2 ? 2.0f : 5.0f));
                    Bx(x, 7.3f, 0.25f, 1.3f, 1.9f, 0.15f, white);
                    Bx(x, 7.3f, 0.3f, 1.0f, 1.6f, 0.1f, cream);
                }
                Bx(-5.9f, 7.8f, 0.25f, 1.3f, 1.9f, 0.15f, red);

                // Large central bay arch + curved balcony at floor 3 (y~9.5)
                Arch(-0.5f, 11.0f, 4.2f, 0.5f, 0.6f, brickD);
                Bx(-1.0f, 11.3f, 0.3f, 4.6f, 2.0f, 0.2f, glass);
                for (int i = 0; i < 5; i++)
                    Bx(-3.0f + i * 1.1f, 11.3f, 0.45f, 0.1f, 2.0f, 0.1f, white);
                // Curved balcony
                for (int i = 0; i < 12; i++)
                {
                    float t = i / 11f;
                    float x = -3.4f + t * 6.0f;
                    float d = 1.1f + 0.5f * Mathf.Sin(t * Mathf.PI);
                    Bx(x, 9.3f, d, 0.6f, 0.2f, 0.9f, stoneD);
                    Bx(x, 9.9f, d + 0.4f, 0.06f, 0.9f, 0.06f, iron);
                    Bx(x, 10.4f, d + 0.4f, 0.6f, 0.06f, 0.06f, iron);
                    if (lod == 0 && (i % 2 == 0)) Flowers(x, 10.5f, d + 0.4f, 0.6f);
                }
                // Oval window right
                Oval(4.7f, 11.6f, 0.85f, 1.35f, 0.35f);
                // Oriel bay carved stone under oval
                Bx(5.0f, 9.7f, 0.8f, 2.4f, 1.2f, 1.0f, stoneD);
                Bx(5.0f, 9.0f, 1.0f, 1.6f, 0.8f, 0.8f, stone);
                Bx(5.0f, 8.4f, 1.0f, 0.8f, 0.6f, 0.6f, stoneD);
                // Left narrow window w/ balcony
                Bx(-5.6f, 11.3f, 0.3f, 1.2f, 2.2f, 0.15f, white);
                Bx(-5.6f, 9.9f, 0.7f, 1.8f, 0.2f, 0.9f, stone);
                Bx(-5.6f, 10.5f, 1.1f, 1.8f, 0.8f, 0.05f, iron);

                // Fourth floor loggia: arches on green columns (y 14-17)
                Bx(0, 14.2f, 0.4f, W - 0.4f, 0.5f, 0.9f, brickD);
                float[] cx = { -6.0f, -4.4f, -2.2f, -0.2f, 1.9f, 3.9f, 5.7f };
                for (int i = 0; i < cx.Length; i++)
                    g.Cylinder(P(cx[i], 14.4f, 0.7f), 0.17f, 2.6f, green, 8);
                for (int i = 0; i < 3; i++)
                {
                    float x0 = i == 0 ? -4.4f : (i == 1 ? -0.2f : 3.9f);
                    float x1 = i == 0 ? -2.2f : (i == 1 ? 1.9f : 5.7f);
                    Arch((x0 + x1) * 0.5f, 17.0f, (x1 - x0) * 0.5f, 0.4f, 0.7f, brick);
                }
                Bx(-6.0f, 15.6f, 0.2f, 1.4f, 2.2f, 0.2f, white);
                Bx(0, 15.6f, 0.2f, W - 2f, 2.4f, 0.15f, brickD);
                Bx(-3.3f, 15.6f, 0.4f, 1.6f, 1.8f, 0.1f, white);
                Bx(0.8f, 15.6f, 0.4f, 1.6f, 1.8f, 0.1f, white);
                Bx(4.8f, 15.6f, 0.4f, 1.6f, 1.8f, 0.1f, glass);
                // green railing
                Bx(0, 14.8f, 1.2f, W - 1f, 0.7f, 0.1f, green);
                if (lod < 2)
                    for (int i = 0; i < 30; i++)
                        Bx(-6.5f + i * 0.45f, 14.8f, 1.2f, 0.06f, 0.9f, 0.08f, greenD);

                // Cornice
                Bx(0, 18.2f, 0.7f, W + 0.4f, 0.5f, 1.4f, brickD);
                Bx(0, 18.6f, 0.9f, W, 0.25f, 1.6f, gold);

                // Facade column strips at sides
                Bx(-hw + 0.1f, 8f, 0.3f, 0.4f, 10f, 0.5f, stoneD);
                Bx(hw - 0.1f, 8f, 0.3f, 0.4f, 10f, 0.5f, stoneD);

                // Fill remainder between 18.6 and 26 in mansard
            }

            void Arch(float cx, float baseY, float halfW, float th, float dep, Color32 c)
            {
                int seg = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
                Vector3 prevO = Vector3.zero, prevI = Vector3.zero;
                float rr = halfW, rh = Mathf.Min(halfW, 0.9f);
                for (int i = 0; i <= seg; i++)
                {
                    float a = Mathf.PI * i / seg;
                    float x = cx + Mathf.Cos(a) * rr;
                    float y = baseY + Mathf.Sin(a) * rh;
                    Vector3 pO = P(x, y + th * 0.5f, dep);
                    if (i > 0)
                    {
                        Vector3 m = (prevO + pO) * 0.5f;
                        g.Beam(prevO - n * 0.2f, pO - n * 0.2f, th, c);
                    }
                    prevO = pO;
                }
            }

            void Oval(float cx, float cy, float rx, float ry, float d)
            {
                int seg = lod == 0 ? 16 : 8;
                Vector3 c0 = P(cx, cy, d + 0.05f);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = 2 * Mathf.PI * i / seg, a1 = 2 * Mathf.PI * (i + 1) / seg;
                    Vector3 p0 = P(cx + Mathf.Cos(a0) * rx, cy + Mathf.Sin(a0) * ry, d + 0.05f);
                    Vector3 p1 = P(cx + Mathf.Cos(a1) * rx, cy + Mathf.Sin(a1) * ry, d + 0.05f);
                    g.Tri(c0, p1, p0, Geo.C(0xE8E6DC));
                    g.Beam(P(cx + Mathf.Cos(a0) * (rx + 0.1f), cy + Mathf.Sin(a0) * (ry + 0.1f), d),
                           P(cx + Mathf.Cos(a1) * (rx + 0.1f), cy + Mathf.Sin(a1) * (ry + 0.1f), d), 0.16f, stoneD);
                }
            }

            void Flowers(float x, float y, float d, float w)
            {
                Bx(x, y, d, w, 0.3f, 0.35f, Geo.C(0x2F5A2A));
                if (lod == 2) return;
                int k = Mathf.Max(2, (int)(w / 0.3f));
                for (int i = 0; i < k; i++)
                    Bx(x - w * 0.5f + (i + 0.5f) * w / k, y + 0.25f, d, 0.2f, 0.2f, 0.2f, i % 2 == 0 ? flower : Geo.C(0xE88AB0));
            }

            void Roof()
            {
                float W = 14.02f;
                // Mansard dark tile with sloped front
                Vector3 a = P(-W * 0.5f, 18.7f, 0.5f), b = P(W * 0.5f, 18.7f, 0.5f);
                Vector3 c = P(W * 0.5f, 24f, -2.5f), d = P(-W * 0.5f, 24f, -2.5f);
                g.Quad(a, d, c, b, roof);
                // Side cheeks
                g.Tri(a, P(-W * 0.5f, 18.7f, -2.5f), d, roofD);
                g.Tri(b, c, P(W * 0.5f, 18.7f, -2.5f), roofD);
                // Dormers with windows
                float[] dx = { -5.2f, -2.6f, 0.2f, 3.0f, 5.4f };
                for (int i = 0; i < dx.Length; i++)
                {
                    Bx(dx[i], 20.3f, -0.5f, 1.3f, 2.0f, 0.5f, white);
                    Bx(dx[i], 20.3f, -0.2f, 1.0f, 1.6f, 0.1f, cream);
                    // sculpted green/gold finials
                    Bx(dx[i], 21.6f, -0.3f, 0.5f, 0.9f, 0.4f, gold);
                    g.Cylinder(P(dx[i], 21.9f, -0.3f), 0.2f, 0.7f, green, 6, 0.04f);
                }
                // top-floor balcony railing with ornaments
                Bx(0, 19.3f, 1.2f, W, 0.15f, 0.2f, iron);
                if (lod < 2)
                    for (int i = 0; i < 24; i++)
                    {
                        float x = -6.6f + i * 0.58f;
                        Bx(x, 19.0f, 1.2f, 0.06f, 0.6f, 0.06f, iron);
                        if (i % 3 == 0) g.Cylinder(P(x, 19.3f, 1.2f), 0.12f, 0.5f, gold, 6, 0.03f);
                    }
                // Terrace greenery & upper volume
                Bx(-3.5f, 24.5f, -3f, 6f, 1.5f, 3f, Geo.C(0xB8A98B));
                Bx(-3.5f, 25.4f, -3f, 5f, 0.3f, 2.4f, Geo.C(0x4C7A3A));
                g.Cylinder(P(-5.5f, 25.0f, -2f), 0.3f, 1.0f, Geo.C(0x3F6B2F), 6, 0.05f);
                // Chimneys
                for (int i = 0; i < 4; i++)
                    Bx(-5f + i * 3.5f, 24.5f, -6f, 0.6f, 1.5f, 0.6f, Geo.C(0xA8603E));
                // Rear wing roof ridge
                g.SurveyCap(f, 22.05f, roof, false);
            }
        }
    }
}
