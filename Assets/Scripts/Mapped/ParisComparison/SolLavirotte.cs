using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;


namespace Haven
{
    public static partial class MappedArt
    {
        internal static void SolLavirotte(Geo g, MapFeature f, int lod)
        {
            new SolRappFacade(g, f, lod).Draw();
        }

        // Local axes follow the Avenue Rapp frontage. Depth is positive toward the street.
        sealed class SolRappFacade
        {
            static readonly Color32 limestone = C(0xb5a486), sand = C(0xc7b89a),
                pale = C(0xdcd2bb), carved = C(0x9d8b72), joint = C(0x706455),
                ceramic = C(0x8a715b), umber = C(0x634b3b), terracotta = C(0x937055),
                ochre = C(0xa38662), copperGreen = C(0x607569), glazeGreen = C(0x87917a),
                iron = C(0x303b32), frame = C(0xc4c2ad), voidDark = C(0x252822),
                glassDark = C(0x404d50), slate = C(0x444851), zinc = C(0x69737a),
                oak = C(0x543627), oakEdge = C(0x805439), soil = C(0x393128);
            static readonly Color32[] flowers = { C(0x92243e), C(0xbf374f), C(0xdb5875), C(0xe99ca3) };
            static readonly Color32[] leaves = { C(0x4e653d), C(0x324b36), C(0x63734b), C(0x7a804c) };
            static readonly float[] lowerBays = { -5.34f, -1.88f, 1.44f, 4.88f };
            static readonly float[] atticBays = { -4.94f, -1.76f, 1.44f, 4.67f };

            readonly Geo g;
            readonly MapFeature f;
            readonly bool detail, distant;
            readonly Vector3 origin, right, front;
            readonly float half, yaw, vertical;
            uint random = 161167068;

            readonly struct Opening
            {
                internal readonly float x, half, sill, spring, crown, curve;
                internal readonly int style;
                internal Opening(float x, float width, float sill, float spring, float crown, int style = 0, float curve = 0)
                {
                    this.x = x; half = width * .5f; this.sill = sill; this.spring = spring;
                    this.crown = crown; this.style = style; this.curve = curve;
                }
                internal float Low(float u) => sill + curve * (1 - Sqrt(Max(0, 1 - u * u)));
                internal float High(float u) => spring + (crown - spring) * Sqrt(Max(0, 1 - u * u));
            }

            internal SolRappFacade(Geo g, MapFeature f, int lod)
            {
                this.g = g; this.f = f;
                detail = lod == Close;
                distant = lod == Far;
                PhotoFacade.Facing(f, 11, out var mid, out front);
                origin = new Vector3(mid.x, Max(0, f.minHeight), mid.z);
                right = Vector3.Cross(front, Vector3.up);
                half = PhotoFacade.Width(f, 11) * .5f;
                yaw = Atan2(-right.z, right.x) * Rad2Deg;
                vertical = (f.height - origin.y) / 26;
            }

            Vector3 P(float x, float y, float d) => origin + right * x + Vector3.up * (y * vertical) + front * d;
            Vector3 Loc(Vector3 p) => new Vector3(Vector3.Dot(p - origin, right), (p.y - origin.y) / vertical, Vector3.Dot(p - origin, front));
            Vector3 P(Vector3 p) => P(p.x, p.y, p.z);
            Vector3 V(float x, float y, float depth) => new Vector3(x, y, depth);
            float Noise()
            {
                random = unchecked(random * 1664525u + 1013904223u);
                return (random >> 8) * (1f / 16777216f);
            }
            Color32 Tone(Color32 color, float range = .16f)
            {
                float multiplier = 1 + (Noise() - .5f) * range;
                return new Color32((byte)Clamp(RoundToInt(color.r * multiplier), 0, 255),
                    (byte)Clamp(RoundToInt(color.g * multiplier), 0, 255),
                    (byte)Clamp(RoundToInt(color.b * multiplier), 0, 255), color.a);
            }

            void Face(float x1, float y1, float x2, float y2, float d, Color32 c)
            {
                if (x2 <= x1 || y2 <= y1) return;
                g.Quad(P(x1, y1, d), P(x1, y2, d), P(x2, y2, d), P(x2, y1, d), c);
            }
            void Box(float x, float y, float d, float w, float h, float depth, Color32 c) =>
                g.Box(P(x, y, d), new Vector3(w, h * vertical, depth), c, yaw);
            void Rod(Vector3 a, Vector3 b, float thickness, Color32 c) => g.Beam(P(a), P(b), thickness, c);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color) => g.Quad(P(a), P(b), P(c), P(d), color);

            internal void Draw()
            {
                Shell();
                StreetWall();
                Roof();
            }

            void Shell()
            {
                int count = PhotoFacade.Faces(f);
                float top = P(0, 19.64f, 0).y;
                g.SurveyCap(f, top, C(0x77746e), false);
                for (int i = 0; i < count; i++)
                {
                    if (i == 11) continue;
                    PhotoFacade.Facing(f, i, out var _, out var outward);
                    Vector3 a = f.points[i], b = f.points[(i + 1) % count];
                    Vector3 across = Vector3.Cross(outward, Vector3.up);
                    if (Vector3.Dot(b - a, across) < 0) (a, b) = (b, a);
                    float width = Vector3.Distance(a, b);
                    a.y = origin.y;
                    Vector3 S(float x, float y, float d = 0) => a + across * x + Vector3.up * (y * vertical) + outward * d;
                    Color32 wall = i == 10 || i == 12 ? C(0xb3a692) : C(0xb2a594);
                    g.Quad(S(0, 0), S(0, 19.64f), S(width, 19.64f), S(width, 0), Tone(wall, .1f));
                    if (distant) continue;
                    for (int floor = 1; floor <= 5; floor++)
                    {
                        float level = floor == 1 ? 4.05f : floor == 2 ? 8.32f : floor == 3 ? 11.78f : floor == 4 ? 15.55f : 18.95f;
                        g.Quad(S(0, level, .03f), S(0, level + .12f, .03f),
                            S(width, level + .12f, .03f), S(width, level, .03f), Tone(wall));
                    }
                    if (i == 10 || (i == 12 && width > 9)) continue;
                    int bays = Max(1, RoundToInt(width / 2.7f));
                    float spacing = width / bays;
                    for (int bay = 0; bay < bays; bay++)
                    {
                        float cx = (bay + .5f) * spacing;
                        float w = Min(1.32f, spacing * .64f);
                        for (int floor = 0; floor < 5; floor++)
                        {
                            float y = floor == 0 ? .75f : floor == 1 ? 4.65f : floor == 2 ? 8.95f : floor == 3 ? 12.2f : 16.08f;
                            float h = floor < 2 ? 2.28f : 2.15f;
                            g.Quad(S(cx - w * .56f, y - .09f, .041f), S(cx - w * .56f, y + h + .09f, .041f),
                                S(cx + w * .56f, y + h + .09f, .041f), S(cx + w * .56f, y - .09f, .041f), pale);
                            g.Quad(S(cx - w * .47f, y, .055f), S(cx - w * .47f, y + h, .055f),
                                S(cx + w * .47f, y + h, .055f), S(cx + w * .47f, y, .055f), Tone(glassDark, .4f));
                            g.Beam(S(cx, y, .065f), S(cx, y + h, .065f), .055f, frame);
                            g.Beam(S(cx - w * .49f, y + h * .72f, .065f), S(cx + w * .49f, y + h * .72f, .065f), .048f, frame);
                        }
                    }
                }
            }

            void StreetWall()
            {
                Course(0, 3.99f, sand, new Opening(-5.08f, 1.64f, .72f, 3.23f, 3.23f),
                    new Opening(-1.90f, 1.54f, .72f, 3.23f, 3.23f),
                    new Opening(1.42f, 2.45f, .12f, 3.16f, 3.78f, 1),
                    new Opening(5.08f, 1.53f, .72f, 3.44f, 3.44f, 2));
                Course(3.99f, 8.32f, limestone,
                    new Opening(-5.34f, 1.98f, 4.34f, 6.88f, 7.36f),
                    new Opening(-1.88f, 1.91f, 4.48f, 6.94f, 7.39f),
                    new Opening(1.44f, 1.89f, 4.45f, 6.99f, 7.40f),
                    new Opening(4.88f, 1.98f, 4.58f, 7.05f, 7.48f));
                Course(8.32f, 11.78f, ceramic,
                    new Opening(-5.13f, 1.88f, 8.57f, 11.21f, 11.21f, 3),
                    new Opening(-1.23f, 1.48f, 8.61f, 11.10f, 11.10f),
                    new Opening(1.83f, 1.35f, 8.64f, 11.12f, 11.12f),
                    new Opening(5.03f, 1.46f, 8.67f, 11.27f, 11.27f));
                Course(11.78f, 15.55f, terracotta,
                    new Opening(-5.18f, 1.80f, 12.12f, 14.41f, 14.68f),
                    new Opening(-1.31f, .98f, 12.42f, 13.99f, 14.6f),
                    new Opening(.23f, 1.60f, 12.42f, 14.38f, 14.82f),
                    new Opening(1.87f, .98f, 12.42f, 14.03f, 14.58f),
                    new Opening(4.84f, 1.61f, 12.4f, 13.83f, 15.14f, 4, 1.43f));
                Course(15.55f, 19.64f, ceramic,
                    new Opening(-5.2f, 1.66f, 16.03f, 18.66f, 19.12f, 2),
                    new Opening(-1.86f, 1.34f, 16.1f, 18.39f, 18.81f),
                    new Opening(1.49f, 1.42f, 16.15f, 18.54f, 18.99f),
                    new Opening(4.87f, 1.54f, 16.12f, 18.57f, 19.03f));
                Box(-3.42f, .31f, .06f, 7.10f, .27f, .33f, pale);
                Box(4.91f, .31f, .06f, 4.10f, .27f, .33f, pale);
                Box(-3.43f, .84f, .08f, 7.07f, .17f, .26f, ochre);
                Box(4.93f, .84f, .08f, 4.05f, .17f, .26f, ochre);
                Portal();

                for (int i = 0; i < lowerBays.Length; i++)
                {
                    float x = lowerBays[i];
                    Arch(x, 1.46f, 6.97f + .05f * i, .94f, .16f, .17f, limestone, 12);
                    Arch(x, 1.66f, 6.89f + .05f * i, 1.09f, .105f, .16f, carved, 12);
                    Balcony(x, 4.33f + i * .05f, 1.98f, .49f, .16f, carved, true);
                    Plaque(x, 4.05f + .05f * i, .13f, 2.64f, .43f, copperGreen, 3);
                    for (int side = -1; side <= 1; side += 2)
                        Scroll(x + side * 1.17f, 6.13f, .21f, .30f, side, carved);
                    if (detail) PlantBox(x, 4.70f + i * .05f, .33f, 1.45f, 8, true);
                }

                Balcony(0, 8.06f, half * 2 + .12f, .77f, .24f, pale, false);
                Balustrade();
                Balcony(-5.19f, 11.9f, 2.35f, .58f, .15f, pale, false);
                IronRail(-5.19f, 12.0f, 2.20f, .55f, .76f, false);
                Balcony(.29f, 12.0f, 5.36f, 1.05f, .26f, pale, true);
                IronRail(.29f, 12.14f, 5.13f, .87f, .91f, true);
                Balcony(4.88f, 12.26f, 3.02f, .93f, .42f, umber, true);
                IronRail(4.87f, 12.48f, 2.17f, .74f, .42f, true);
                Corbel(4.87f, 11.04f, 12.22f, 1.17f, .75f, terracotta);
                for (int i = -2; i <= 2; i++)
                    Corbel(.29f + i * .83f, 11.36f - (i == 0 ? .22f : 0), 11.94f, .33f, .77f, terracotta);

                Arch(-.07f, 3.83f, 13.10f, 2.43f, .37f, .38f, ceramic, 22);
                Arch(-.07f, 3.78f, 13.04f, 2.40f, .105f, .54f, umber, 22);
                Arch(-.07f, 3.97f, 13.07f, 2.61f, .095f, .42f, ochre, 22);
                Arch(4.86f, 1.16f, 13.88f, 1.60f, .13f, .16f, carved, 15);
                Arch(4.86f, 1.29f, 13.89f, 1.69f, .11f, .13f, terracotta, 15);
                if (detail)
                {
                    PlantBox(-5.2f, 12.18f, .36f, 1.34f, 8, false);
                    PlantBox(-1.42f, 12.27f, .72f, 1.03f, 8, true);
                    PlantBox(.02f, 12.31f, .84f, 1.02f, 10, true);
                    PlantBox(1.63f, 12.27f, .74f, 1.12f, 9, true);
                    PlantBox(4.78f, 12.44f, .65f, .84f, 6, false);
                }
                Loggia();
            }

            void Course(float low, float high, Color32 color, params Opening[] openings)
            {
                float begin = -half;
                foreach (var opening in openings)
                {
                    float left = opening.x - opening.half, end = opening.x + opening.half;
                    Masonry(begin, left, low, high, color);
                    int pieces = opening.crown == opening.spring && opening.curve == 0 ? 1 : (detail ? 16 : 8);
                    for (int i = 0; i < pieces; i++)
                    {
                        float u1 = -1 + 2f * i / pieces, u2 = -1 + 2f * (i + 1) / pieces;
                        float x1 = opening.x + opening.half * u1, x2 = opening.x + opening.half * u2;
                        float l1 = opening.Low(u1), l2 = opening.Low(u2), h1 = opening.High(u1), h2 = opening.High(u2);
                        bool straight = pieces == 1;
                        if (straight)
                        {
                            Masonry(x1, x2, low, l1, color);
                            Masonry(x1, x2, h1, high, color);
                        }
                        else
                        {
                            float sillCourse = Min(l1, l2);
                            float lintelCourse = Max(h1, h2);
                            Face(x1, low, x2, sillCourse, 0, color);
                            Face(x1, lintelCourse, x2, high, 0, color);
                            if (l1 < l2) g.Tri(P(x1, l1, 0), P(x2, l2, 0), P(x2, l1, 0), color);
                            if (l1 > l2) g.Tri(P(x1, l2, 0), P(x1, l1, 0), P(x2, l2, 0), color);
                            if (h1 < h2) g.Tri(P(x1, h1, 0), P(x1, h2, 0), P(x2, h2, 0), color);
                            if (h1 > h2) g.Tri(P(x1, h1, 0), P(x2, h1, 0), P(x2, h2, 0), color);
                        }
                        Quad(V(x1, l1, -.21f), V(x1, h1, -.21f), V(x2, h2, -.21f), V(x2, l2, -.21f),
                            opening.style == 1 ? oak : opening.style == 3 ? C(0x68504a) : Tone(glassDark, .13f));
                        Quad(V(x1, h1, -.21f), V(x1, h1, 0), V(x2, h2, 0), V(x2, h2, -.21f), joint);
                        Quad(V(x1, l1, 0), V(x1, l1, -.21f), V(x2, l2, -.21f), V(x2, l2, 0), carved);
                    }
                    float edgeSill = opening.Low(1), edgeHead = opening.spring;
                    if (edgeHead > edgeSill + .001f)
                    {
                        Quad(V(left, edgeSill, -.21f), V(left, edgeHead, -.21f), V(left, edgeHead, 0), V(left, edgeSill, 0), joint);
                        Quad(V(end, edgeSill, 0), V(end, edgeHead, 0), V(end, edgeHead, -.21f), V(end, edgeSill, -.21f), ochre);
                    }
                    if (opening.style != 1) Window(opening);
                    begin = end;
                }
                Masonry(begin, half, low, high, color);
            }

            void Masonry(float left, float end, float low, float high, Color32 color)
            {
                if (end - left < .001f || high - low < .001f) return;
                Face(left, low, end, high, -.013f, Color32.Lerp(joint, color, .28f));
                if (distant) return;
                int courses = Max(1, RoundToInt((high - low) / (low < 8.32f ? .67f : .48f)));
                for (int row = 0; row < courses; row++)
                {
                    float y = Lerp(low, high, row / (float)courses), y2 = Lerp(low, high, (row + 1f) / courses);
                    float period = low < 8.32f ? 1.12f : .84f;
                    float first = Floor((left - (row & 1) * period * .5f) / period) * period + (row & 1) * period * .5f;
                    for (float x = first; x < end; x += period)
                        Face(Max(left, x + .009f), y + .008f, Min(end, x + period - .009f), y2 - .008f,
                            Noise() * .007f, Tone(color, low < 8.32f ? .15f : .30f));
                }
            }

            void Window(Opening o)
            {
                float left = o.x - o.half, width = o.half * 2;
                float depth = -.116f;
                if (o.style == 2)
                {
                    Face(left + .08f, o.sill + .08f, o.x + o.half - .08f, o.spring - .04f, -.13f, C(0xb9b9aa));
                    if (detail)
                        for (float y = o.sill + .15f; y < o.spring - .08f; y += .102f)
                            Face(left + .11f, y, o.x + o.half - .11f, y + .015f, -.125f, C(0x999d92));
                }
                else if (o.style != 4)
                {
                    float head = Min(o.spring - .15f, o.sill + (o.crown - o.sill) * .76f);
                    Face(left + .12f, head + .06f, o.x + o.half - .12f, o.spring - .08f, -.205f, C(0x565f60));
                    if (detail && o.style == 0)
                    {
                        Color32 curtain = Noise() > .55f ? C(0xb1aea0) : C(0x696456);
                        Face(left + .13f, o.sill + .11f, left + width * .32f, head - .01f, -.198f, curtain);
                        Face(o.x + width * .31f, o.sill + .11f, o.x + o.half - .10f, head - .01f, -.197f, curtain);
                    }
                    Box(o.x, head, depth, width - .04f, .063f, .059f, frame);
                }
                float bar = o.style == 4 ? .066f : .083f;
                Box(o.x, (o.sill + o.crown) * .5f, depth, bar, o.crown - o.sill - .06f, .077f, frame);
                if (o.style == 4)
                {
                    Box(o.x, (o.sill + o.crown) * .5f, depth, width - .05f, .061f, .064f, frame);
                    Ellipse(o.x, (o.sill + o.crown) * .5f, o.half, (o.crown - o.sill) * .5f, depth, .067f, frame);
                    return;
                }
                for (int s = -1; s <= 1; s += 2)
                    Box(o.x + s * (o.half - .032f), (o.sill + o.spring) * .5f, depth, .064f, o.spring - o.sill, .077f, frame);
                Box(o.x, o.sill + .034f, depth, width, .072f, .082f, frame);
                if (o.crown > o.spring) Arch(o.x, o.half, o.spring, o.crown - o.spring, .065f, depth, frame, 12);
                else Box(o.x, o.spring - .033f, depth, width, .071f, .082f, frame);
                if (o.sill < 12.30f)
                    Box(o.x, o.sill - .035f, .01f, width + .18f, .073f, .20f, o.sill < 8 ? limestone : pale);
            }

            void Arch(float x, float radius, float spring, float rise, float trim, float depth, Color32 color, int segments)
            {
                int n = distant ? Max(5, segments / 2) : segments;
                for (int i = 0; i < n; i++)
                {
                    float a = PI * i / n, b = PI * (i + 1f) / n;
                    Vector3 A(float angle, float width, float d) =>
                        V(x + Cos(angle) * (radius + width), spring + Sin(angle) * (rise + width), d);
                    var c = Tone(color, trim > .10f ? .32f : .09f);
                    Quad(A(b, -trim * .5f, depth), A(b, trim * .5f, depth), A(a, trim * .5f, depth), A(a, -trim * .5f, depth), c);
                    Quad(A(b, trim * .5f, depth), A(b, trim * .5f, depth - .078f),
                        A(a, trim * .5f, depth - .078f), A(a, trim * .5f, depth), color);
                    Quad(A(b, -trim * .5f, depth - .078f), A(b, -trim * .5f, depth),
                        A(a, -trim * .5f, depth), A(a, -trim * .5f, depth - .078f), c);
                }
            }

            void Ellipse(float x, float y, float rx, float ry, float depth, float width, Color32 color)
            {
                int n = detail ? 24 : 14;
                Vector3 Point(float a) => V(x + rx * Cos(a), y + ry * Sin(a), depth);
                for (int i = 0; i < n; i++) Rod(Point(2 * PI * i / n), Point(2 * PI * (i + 1f) / n), width, color);
            }

            void Scroll(float x, float y, float depth, float radius, float direction, Color32 color, float width = .058f)
            {
                int n = detail ? 14 : 8;
                Vector3 Point(float t)
                {
                    float a = t * PI * 2.0f, r = radius * Lerp(1, .10f, t);
                    return V(x + direction * Cos(a) * r, y + Sin(a) * r, depth + .06f * t);
                }
                for (int i = 0; i < n; i++) Rod(Point(i / (float)n), Point((i + 1f) / n), width, color);
            }

            void Leaf(Vector3 start, Vector3 end, float width, float relief, Color32 color)
            {
                Vector3 direction = end - start;
                Vector3 perpendicular = new Vector3(-direction.y, direction.x, 0).normalized * width;
                Vector3 shoulder = Vector3.Lerp(start, end, .43f);
                Vector3 ridge = shoulder + V(0, 0, relief);
                Vector3 a = shoulder + perpendicular, b = shoulder - perpendicular;
                g.Tri(P(start), P(ridge), P(b), Tone(color, .13f));
                g.Tri(P(b), P(ridge), P(end), color);
                g.Tri(P(end), P(ridge), P(a), Tone(color, .16f));
                g.Tri(P(a), P(ridge), P(start), color);
            }

            // A carved tendril is a rectangular stone rib with curved taper and leaf tips.
            void Stem(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, Color32 color)
            {
                int n = detail ? 12 : 7;
                Vector3 prev = a;
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n, s = 1 - t;
                    Vector3 next = a * (s * s * s) + b * (3 * t * s * s) + c * (3 * t * t * s) + d * (t * t * t);
                    Rod(prev, next, width * Lerp(1, .42f, t), color);
                    prev = next;
                }
            }

            void Plaque(float x, float y, float d, float width, float height, Color32 color, int blooms)
            {
                Box(x, y, d - .037f, width, height, .075f, Tone(color, .18f));
                Box(x, y - height * .48f, d, width, .038f, .054f, color);
                Box(x, y + height * .48f, d, width, .038f, .054f, color);
                if (distant) return;
                for (int i = 0; i < blooms; i++)
                {
                    float mid = x + width * ((i + .5f) / blooms - .5f);
                    float delta = width * .39f / blooms;
                    Stem(V(mid - delta, y - height * .27f, d), V(mid - delta * .4f, y + height * .68f, d + .04f),
                        V(mid + delta * .5f, y - height * .68f, d + .04f), V(mid + delta, y + height * .27f, d), .048f, glazeGreen);
                    Leaf(V(mid - delta * .5f, y, d), V(mid - delta, y + height * .33f, d), .07f, .045f, glazeGreen);
                    Leaf(V(mid + delta * .5f, y, d), V(mid + delta, y - height * .33f, d), .065f, .043f, glazeGreen);
                }
            }

            void Portal()
            {
                const float x = 1.42f;
                Box(x, .12f, .043f, 2.72f, .22f, .63f, carved);
                Arch(x, 1.26f, 3.14f, .65f, .17f, -.077f, oakEdge, 16);
                Arch(x, 1.40f, 3.17f, .85f, .23f, .21f, limestone, 16);
                Arch(x, 1.55f, 3.16f, 1.01f, .17f, .12f, carved, 18);
                Box(x, 1.54f, -.085f, .14f, 2.95f, .12f, oakEdge);
                Face(x - 1.18f, .24f, x + 1.18f, .83f, -.176f, oakEdge);
                for (int s = -1; s <= 1; s += 2)
                {
                    float leaf = x + s * .57f;
                    Box(x + s * 1.30f, 1.68f, .036f, .13f, 2.99f, .26f, oakEdge);
                    Stem(V(x + s * 1.50f, .11f, .23f), V(x + s * 2.02f, .96f, .28f),
                        V(x + s * 1.79f, 2.38f, .39f), V(x + s * 1.38f, 3.42f, .31f), .19f, sand);
                    Stem(V(x + s * 1.65f, .35f, .30f), V(x + s * 1.29f, 1.85f, .33f),
                        V(x + s * 2.00f, 3.20f, .38f), V(x + s * 1.63f, 4.40f, .29f), .13f, carved);
                    Stem(V(x + s * .59f, 3.94f, .31f), V(x + s * 1.26f, 4.41f, .38f),
                        V(x + s * 2.15f, 4.83f, .46f), V(x + s * 1.64f, 6.29f, .25f), .17f, limestone);
                    Scroll(x + s * 1.69f, 4.51f, .27f, .28f, s, carved, .12f);
                    DoorLobe(leaf, 1.64f, .42f, .86f, s, 0);
                    DoorLobe(leaf + s * .06f, 3.05f, .51f, .52f, -s, .18f);
                    Box(leaf, .52f, -.136f, .76f, .31f, .041f, oak);
                    if (!distant)
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            float y = 1.23f + i * .39f, off = 1.48f + .28f * Sin(i * .58f);
                            Leaf(V(x + s * off, y, .30f), V(x + s * (off + .27f), y + .30f, .30f), .12f, .13f, limestone);
                            Leaf(V(x + s * off, y + .06f, .32f), V(x + s * (off - .16f), y + .28f, .31f), .09f, .08f, ochre);
                        }
                        for (int i = 0; i < 4; i++)
                        {
                            float y = 4.04f + i * .45f, off = 1.46f + .18f * i;
                            Leaf(V(x + s * (off - .20f), y, .29f), V(x + s * off, y + .45f, .36f), .14f, .12f, sand);
                        }
                    }
                }
                Leaf(V(x - .34f, 3.92f, .29f), V(x, 4.53f, .27f), .20f, .19f, sand);
                Leaf(V(x + .34f, 3.92f, .28f), V(x, 4.53f, .27f), .20f, .19f, sand);
                Plaque(-.92f, 3.73f, .06f, .20f, .19f, C(0x375274), 1);
            }

            void DoorLobe(float x, float y, float w, float h, float lean, float shift)
            {
                Vector3 Contour(float a)
                {
                    float taper = 1 + shift * Sin(a);
                    return V(x + w * Cos(a) * taper + lean * .15f * Sin(a), y + h * Sin(a), -.127f);
                }
                for (int i = 0; i < 20; i++)
                {
                    Vector3 a = Contour(i * PI / 10), b = Contour((i + 1) * PI / 10);
                    g.Tri(P(x, y, -.141f), P(b.x, b.y, -.141f), P(a.x, a.y, -.141f), voidDark);
                    Rod(a, b, .065f, oakEdge);
                }
                if (distant) return;
                for (int i = -2; i <= 2; i++)
                {
                    float t = i * .14f;
                    Stem(V(x + t * w, y - h * .88f, -.115f), V(x - t * w * 2, y - h * .28f, -.113f),
                        V(x + t * w * 3, y + h * .17f, -.113f), V(x + lean * .12f + t * w * 2.38f, y + h * .67f, -.116f), .032f, iron);
                }
            }

            float Apron(float u, float depth, bool bowed) => bowed ? depth * (.40f + .60f * Sqrt(Max(0, 1 - u * u))) : depth;
            void Balcony(float x, float y, float width, float depth, float thickness, Color32 color, bool bowed)
            {
                int n = bowed ? (detail ? 12 : 7) : 1;
                for (int i = 0; i < n; i++)
                {
                    float u = -1 + 2f * i / n, v = -1 + 2f * (i + 1f) / n;
                    float a = x + width * .5f * u, b = x + width * .5f * v;
                    float d = Apron(u, depth, bowed), e = Apron(v, depth, bowed);
                    Quad(V(a, y, -.015f), V(b, y, -.015f), V(b, y, e), V(a, y, d), color);
                    Quad(V(a, y - thickness, d * .94f), V(a, y, d), V(b, y, e), V(b, y - thickness, e * .94f), Tone(color, .12f));
                    Quad(V(a, y - thickness, d * .94f), V(b, y - thickness, e * .94f), V(b, y - thickness, -.013f), V(a, y - thickness, -.013f), carved);
                    Rod(V(a, y - thickness * .32f, d), V(b, y - thickness * .32f, e), .058f, color);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    float at = x + s * width * .5f, end = Apron(1, depth, bowed);
                    Vector3 a = V(at, y - thickness, -.012f), b = V(at, y - thickness, end * .94f);
                    Vector3 c = V(at, y, end), d = V(at, y, -.012f);
                    if (s > 0) Quad(a, b, c, d, color); else Quad(d, c, b, a, color);
                }
            }

            void IronRail(float x, float bottom, float width, float depth, float height, bool bowed)
            {
                int n = Max(3, RoundToInt(width / .33f));
                Vector3 RailPoint(int i, float y)
                {
                    float u = -1 + 2f * i / n;
                    return V(x + width * u * .5f, y, Apron(u, depth, bowed));
                }
                for (int i = 0; i <= n; i++)
                {
                    var root = RailPoint(i, bottom);
                    var head = RailPoint(i, bottom + height);
                    Rod(root, head, i % 4 == 0 ? .065f : .033f, iron);
                    if (i == n) continue;
                    Rod(head, RailPoint(i + 1, bottom + height), .066f, iron);
                    Rod(root + V(0, .088f, 0), RailPoint(i + 1, bottom + .088f), .044f, iron);
                    if (detail)
                    {
                        var center = (root + RailPoint(i + 1, bottom)) * .5f;
                        Stem(center + V(-.13f, height * .17f, 0), center + V(.26f, height * .49f, .04f),
                            center + V(-.25f, height * .58f, .03f), center + V(.14f, height * .91f, 0), .041f, iron);
                        Scroll(center.x, bottom + height * .70f, center.z, .105f, i % 2 == 0 ? 1 : -1, iron, .024f);
                    }
                }
                foreach (int i in new[] { 0, n })
                {
                    var a = RailPoint(i, bottom + height);
                    Rod(a, V(a.x, a.y, depth < 0 ? depth - .24f : -.02f), .055f, iron);
                }
            }

            void Corbel(float x, float low, float top, float width, float depth, Color32 color)
            {
                Vector3 Center(float t) => V(x, Lerp(low, top, t), depth * Pow(t, .78f) * .85f);
                int n = detail ? 8 : 4;
                Vector3 Ring(Vector3 p, float w, int side) => p + V(w * Cos(side * PI / 4), 0, w * .52f * Sin(side * PI / 4));
                for (int row = 0; row < n; row++)
                {
                    float a = row / (float)n, b = (row + 1f) / n;
                    float wa = width * Lerp(.12f, .56f, Pow(a, .63f)), wb = width * Lerp(.12f, .56f, Pow(b, .63f));
                    for (int s = 0; s < 8; s++)
                        Quad(Ring(Center(a), wa, s), Ring(Center(a), wa, s + 1), Ring(Center(b), wb, s + 1), Ring(Center(b), wb, s), Tone(color, .13f));
                }
                if (!distant) Scroll(x, low + (top - low) * .42f, depth * .61f, width * .29f, 1, umber, .075f);
            }

            void Balustrade()
            {
                Box(0, 8.23f, .71f, half * 2 + .11f, .13f, .22f, limestone);
                Box(0, 9.05f, .70f, half * 2 + .14f, .14f, .22f, pale);
                for (int i = 0; i <= 4; i++)
                {
                    float left = Lerp(-half + .24f, half - .24f, i / 4f);
                    Box(left, 8.69f, .69f, .36f, 1.00f, .32f, limestone);
                    Box(left, 9.20f, .69f, .42f, .15f, .38f, pale);
                    Leaf(V(left, 9.20f, .80f), V(left, 9.47f, .72f), .10f, .06f, carved);
                    if (i == 4) continue;
                    int n = distant ? 6 : 12;
                    for (int j = 1; j <= n; j++)
                    {
                        float x = left + (half * 2 - .48f) * .25f * j / (n + 1f);
                        Lathe(x, 8.28f, .70f, .69f, .095f, Tone(sand), new[] { .54f, .66f, 1f, .78f, .43f, .38f, .55f }, detail ? 8 : 5);
                    }
                }
            }

            void Lathe(float x, float y, float d, float height, float radius, Color32 color, float[] rings, int segments)
            {
                Vector3 R(int ring, int i)
                {
                    float a = i * 2 * PI / segments, r = radius * rings[ring];
                    return V(x + Cos(a) * r, y + height * ring / (rings.Length - 1f), d + Sin(a) * r);
                }
                for (int row = 0; row < rings.Length - 1; row++)
                {
                    int start = g.Count;
                    for (int i = 0; i < segments; i++)
                        Quad(R(row, i), R(row, i + 1), R(row + 1, i + 1), R(row + 1, i), color);
                    g.ShadeRing(start, segments);
                }
            }

            void PlantBox(float x, float y, float d, float width, int count, bool blossom)
            {
                Box(x, y, d, width, .18f, .32f, soil);
                for (int i = 0; i < count; i++)
                {
                    float cx = x + (Noise() - .5f) * width, cz = d + (Noise() - .5f) * .25f, stem = .15f + Noise() * .38f;
                    float bloomX = cx + (Noise() - .5f) * .25f, bloomZ = cz + .075f;
                    Rod(V(cx, y + .05f, cz), V(bloomX, y + stem, bloomZ), .021f, leaves[i % leaves.Length]);
                    for (int j = -1; j <= 1; j += 2)
                        Leaf(V(cx, y + stem * .55f, cz), V(cx + j * .19f, y + stem * .82f, cz + .09f), .07f, .055f, leaves[(i + (j < 0 ? 1 : 2)) % leaves.Length]);
                    if (blossom)
                    {
                        Color32 bloom = flowers[i % flowers.Length];
                        for (int j = 0; j < 5; j++)
                        {
                            float a = j * 2 * PI / 5;
                            Leaf(V(bloomX, y + stem, bloomZ), V(bloomX + .091f * Cos(a), y + stem + .082f * Sin(a), bloomZ + .024f), .037f, .025f, bloom);
                        }
                    }
                }
            }

            void Loggia()
            {
                Balcony(0, 15.79f, half * 2 + .08f, .52f, .39f, umber, true);
                Balcony(0, 19.67f, half * 2 + .06f, .52f, .25f, ceramic, true);
                float[] posts = { -6.62f, -3.85f, -2.88f, -.86f, .06f, 2.64f, 3.62f, 6.64f };
                for (int i = 0; i < posts.Length; i++)
                {
                    float x = posts[i];
                    Color32 enamel = i == 0 || i == posts.Length - 1 ? terracotta : Tone(copperGreen, .20f);
                    Lathe(x, 15.81f, .35f, 2.85f, .17f, enamel,
                        new[] { 1.22f, .91f, .76f, .74f, .70f, .72f, .83f, 1.16f }, 10);
                    Lathe(x, 18.47f, .36f, .37f, .22f, carved, new[] { .67f, .72f, 1.04f, 1.04f }, 9);
                    Lathe(x, 15.83f, .37f, .46f, .19f, glazeGreen, new[] { 1.03f, 1, .81f, .55f }, 9);
                    if (i + 1 == posts.Length) break;
                    float end = posts[i + 1], mid = (x + end) * .5f, span = end - x;
                    float spring = span < 1.09f ? 18.67f : 18.55f;
                    float rise = span < 1.09f ? .59f : .89f;
                    Arch(mid, span * .49f, spring, rise, .23f, .42f, terracotta, 15);
                    Arch(mid, span * .49f - .13f, spring, rise - .115f, .077f, .46f, umber, 15);
                    if (!distant)
                    {
                        for (int j = 1; j < 8; j++)
                        {
                            float a = PI * j / 8f;
                            Leaf(V(mid + Cos(a) * span * .41f, spring + Sin(a) * (rise - .15f), .41f),
                                V(mid + Cos(a) * span * .54f, spring + Sin(a) * (rise + .07f), .44f), .050f, .069f, ochre);
                        }
                    }
                    Plaque(mid, 16.22f, .39f, span - .24f, .62f, copperGreen, Max(1, RoundToInt(span / .42f)));
                }
                Box(0, 16.57f, .37f, half * 2 - .08f, .13f, .17f, umber);
                Box(0, 19.62f, .42f, half * 2 + .10f, .14f, .31f, ochre);
                Scroll(-6.68f, 19.55f, .51f, .30f, -1, ochre, .076f);
                Scroll(6.68f, 19.59f, .55f, .33f, 1, ochre, .081f);
            }

            void TiledSlope(float left, float rightEdge, float low, float high, float frontDepth, float backDepth)
            {
                Vector3 aBase = V(left, low, frontDepth), bBase = V(left, high, backDepth);
                Vector3 cBase = V(rightEdge, high, backDepth), dBase = V(rightEdge, low, frontDepth);
                if (backDepth < frontDepth) Quad(aBase, bBase, cBase, dBase, slate);
                else Quad(dBase, cBase, bBase, aBase, slate);
                if (distant) return;
                int rows = Max(2, CeilToInt((high - low) / (detail ? .145f : .30f)));
                const float tileWidth = .275f;
                for (int row = 0; row < rows; row++)
                {
                    float a = row / (float)rows, b = (row + 1f) / rows;
                    float y = Lerp(low, high, a), y2 = Lerp(low, high, b);
                    float d = Lerp(frontDepth, backDepth, a) + (backDepth < frontDepth ? .026f : -.026f);
                    float e = Lerp(frontDepth, backDepth, b) + (backDepth < frontDepth ? .021f : -.021f);
                    float start = left - ((row & 1) == 0 ? 0 : tileWidth * .5f);
                    for (float x = start; x < rightEdge; x += tileWidth)
                    {
                        float l = Max(left, x + .011f), r = Min(rightEdge, x + tileWidth - .011f);
                        if (r <= l) continue;
                        Color32 tile = Tone(slate, .55f);
                        if (backDepth < frontDepth)
                            Quad(V(l, y + .007f, d), V(l, y2 - .013f, e), V(r, y2 - .013f, e), V(r, y + .007f, d), tile);
                        else
                            Quad(V(r, y + .007f, d), V(r, y2 - .013f, e), V(l, y2 - .013f, e), V(l, y + .007f, d), tile);
                    }
                }
            }

            void Roof()
            {
                const float lip = 19.68f, knee = 22.8f, kneeDepth = -1.12f;
                float split = -.20f;
                TiledSlope(-half, half, lip, knee, -.009f, kneeDepth);
                // An inhabited terrace sits beside the taller right-hand mansard.
                Box((-half + split) * .5f, knee - .07f, -3.38f, split + half, .15f, 4.55f, C(0x9c9788));
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (half - .015f);
                    Vector3 a = V(x, lip, -.009f), b = V(x, knee, kneeDepth);
                    Vector3 c = V(x, knee, -7.7f), d = V(x, lip, -7.70f);
                    if (s > 0) Quad(a, b, c, d, limestone); else Quad(a, d, c, b, limestone);
                }
                Box(0, 21.2f, -7.56f, half * 1.98f, 3.11f, .30f, limestone);
                Box((-half + split) * .5f, 23.70f, -5.57f, split + half - .20f, 1.63f, 4.0f, sand);
                TiledSlope(-half + .09f, split - .08f, 24.21f, 24.85f, -3.64f, -4.68f);
                Box((-half + split) * .5f, 24.80f, -5.95f, split + half - .08f, .13f, 2.56f, zinc);
                Box(-3.72f, 22.83f, -1.19f, 6.29f, .16f, .22f, glazeGreen);
                IronRail(-3.72f, 22.88f, 6.10f, -1.18f, .69f, false);
                Face(-5.77f, 22.95f, -2.02f, 24.09f, -3.545f, glassDark);
                for (int i = 0; i <= 5; i++)
                    Box(Lerp(-5.76f, -2.03f, i / 5f), 23.52f, -3.525f, .067f, 1.15f, .078f, frame);
                Box(-3.90f, 24.12f, -3.43f, 4.06f, .17f, .69f, limestone);

                TiledSlope(split, half, knee, 25.90f, kneeDepth, -2.57f);
                TiledSlope(split, half, 24.51f, 25.90f, -7.80f, -2.57f);
                // A vertical pair of rendered end cheeks supports the ridge.
                foreach (float x in new[] { split, half })
                {
                    Vector3 a = V(x, 22.78f, kneeDepth), b = V(x, 25.90f, -2.57f);
                    Vector3 c = V(x, 24.51f, -7.80f), d = V(x, 22.78f, -7.80f);
                    if (x > 0) Quad(a, b, c, d, sand); else Quad(a, d, c, b, sand);
                }
                Box((split + half) * .5f, 23.66f, -7.70f, half - split, 1.69f, .19f, sand);
                Box((split + half) * .5f, 25.89f, -2.59f, half - split + .13f, .17f, .20f, zinc);

                for (int i = 0; i < atticBays.Length; i++)
                    Dormer(atticBays[i], 19.94f, i, i == 3 ? 1.56f : 1.46f);
                UpperDormer(3.43f);
                for (int i = 0; i < 3; i++)
                {
                    float x = i == 0 ? -5.90f : i == 1 ? .69f : 6.08f;
                    float bottom = i == 0 ? 24.83f : 24.98f;
                    Box(x, bottom + .38f, -5.68f - i * .49f, .58f, .91f, .53f, sand);
                    Box(x, bottom + .81f, -5.68f - i * .49f, .69f, .12f, .65f, limestone);
                    g.Cylinder(P(x, bottom + .85f, -5.68f - i * .49f), .11f, .28f, C(0x955c46), 8, .14f);
                }
                // Small service heads break up the long, inferred courtyard roof.
                Box(3.2f, 20.02f, -10.0f, 3.0f, .78f, 2.28f, sand);
                Box(3.2f, 20.46f, -10.0f, 3.14f, .15f, 2.42f, zinc);
                Box(5.30f, 20.08f, -15.24f, 1.39f, .88f, 1.67f, sand);
                Box(5.30f, 20.56f, -15.24f, 1.55f, .17f, 1.80f, zinc);
                Box(2.34f, 19.99f, -20.23f, 1.28f, .72f, 1.50f, sand);
                Box(2.34f, 20.40f, -20.23f, 1.42f, .15f, 1.63f, zinc);
            }

            void Dormer(float x, float sill, int index, float width)
            {
                const float plane = -.125f;
                float h = 2.20f, crown = sill + h;
                Box(x, sill + h * .5f, -.66f, width + .22f, h, 1.05f, umber);
                Face(x - width * .5f, sill, x + width * .5f, crown, plane, C(0xc5c4b8));
                Box(x, sill + h * .5f, plane + .035f, .048f, h, .059f, frame);
                Box(x, sill - .04f, plane + .063f, width + .32f, .09f, .16f, limestone);
                if (detail)
                    for (float y = sill + .09f; y < crown - .02f; y += .104f)
                        Face(x - width * .48f, y, x + width * .48f, y + .016f, plane + .004f, C(0x989e96));
                for (int s = -1; s <= 1; s += 2)
                {
                    float jamb = x + s * (width * .5f + .108f);
                    Box(jamb, sill + h * .5f, -.120f, .16f, h + .13f, .19f, terracotta);
                    Stem(V(jamb, crown - .25f, -.012f), V(jamb + s * .68f, crown + .42f, -.08f),
                        V(x + s * .22f, crown + .32f, -.09f), V(x + s * .16f, crown + .85f, -.29f), .10f, glazeGreen);
                    Scroll(jamb + s * .16f, crown + .17f, -.054f, .19f, s, glazeGreen);
                    Leaf(V(jamb, crown - .28f, -.061f), V(jamb + s * .28f, crown + .49f, -.15f), .14f, .11f, glazeGreen);
                    Leaf(V(x, crown + .20f, -.02f), V(x + s * .23f, crown + 1.06f, -.27f), .14f, .15f, copperGreen);
                    Lathe(jamb, sill - .08f, .25f, .67f, .10f, glazeGreen, new[] { .9f, .78f, .65f, .69f, 1f }, 7);
                }
                Leaf(V(x, crown - .04f, .03f), V(x, crown + 1.08f, -.30f), .19f, .20f, glazeGreen);
                Box(x, crown + .011f, -.092f, width + .29f, .11f, .21f, oak);
                Balcony(x, sill - .13f, width + .47f, .44f, .14f, ceramic, true);
                IronRail(x, sill - .09f, width + .24f, .39f, .78f, true);
                if (detail && index % 2 == 0) PlantBox(x, sill + .08f, .19f, .69f, 5, false);
            }

            void UpperDormer(float x)
            {
                const float y = 23.72f, d = -1.37f;
                Box(x, y + .74f, -1.91f, 1.53f, 1.61f, 1.05f, limestone);
                Face(x - .43f, y + .07f, x + .43f, y + 1.10f, d + .032f, C(0x6b7e83));
                for (int i = 0; i < 14; i++)
                {
                    float a = i * PI / 14, b = (i + 1f) * PI / 14;
                    g.Tri(P(x, y + 1.09f, d + .033f), P(x + Cos(b) * .43f, y + 1.09f + Sin(b) * .36f, d + .033f),
                        P(x + Cos(a) * .43f, y + 1.09f + Sin(a) * .36f, d + .033f), C(0x6b7e83));
                }
                Arch(x, .46f, y + 1.09f, .38f, .087f, d + .073f, pale, 14);
                Box(x, y + .061f, d + .076f, 1.10f, .12f, .18f, carved);
                Box(x, y + .59f, d + .053f, .045f, 1.05f, .07f, frame);
                Vector3 peak = V(x, y + 1.91f, d + .09f);
                Vector3 left = V(x - .83f, y + 1.53f, d + .095f);
                Vector3 rightEdge = V(x + .83f, y + 1.53f, d + .095f);
                g.Tri(P(left), P(peak), P(rightEdge), sand);
                Rod(left, peak, .115f, pale);
                Rod(peak, rightEdge, .115f, pale);
            }
        }
    }
}
