using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gyroslash.Round
{
    public static class ColosseumBuilder
    {
        public sealed class MeshBuilder
        {
            private readonly List<Vector3> _verts = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _tris = new List<int>();

            /// <summary>Eklenen her köşeye uygulanır; prop'ları kendi yerelinde kurup arenaya yerleştirmek için.</summary>
            public Matrix4x4 Xform = Matrix4x4.identity;

            public void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
            {
                var i = _verts.Count;
                _verts.Add(Xform.MultiplyPoint3x4(v0));
                _verts.Add(Xform.MultiplyPoint3x4(v1));
                _verts.Add(Xform.MultiplyPoint3x4(v2));
                _verts.Add(Xform.MultiplyPoint3x4(v3));
                _uvs.Add(uv0);
                _uvs.Add(uv1);
                _uvs.Add(uv2);
                _uvs.Add(uv3);
                _tris.Add(i);
                _tris.Add(i + 1);
                _tris.Add(i + 2);
                _tris.Add(i);
                _tris.Add(i + 2);
                _tris.Add(i + 3);
            }

            public void AddDoubleQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
            {
                AddQuad(v0, v1, v2, v3, uv0, uv1, uv2, uv3);
                AddQuad(v3, v2, v1, v0, uv3, uv2, uv1, uv0);
            }

            public void AddBox(Vector3 center, Vector3 size, Quaternion rot, Rect uv)
            {
                var hx = size.x * 0.5f;
                var hy = size.y * 0.5f;
                var hz = size.z * 0.5f;

                var p0 = center + rot * new Vector3(-hx, -hy, -hz);
                var p1 = center + rot * new Vector3(-hx, hy, -hz);
                var p2 = center + rot * new Vector3(hx, hy, -hz);
                var p3 = center + rot * new Vector3(hx, -hy, -hz);
                var p4 = center + rot * new Vector3(-hx, -hy, hz);
                var p5 = center + rot * new Vector3(-hx, hy, hz);
                var p6 = center + rot * new Vector3(hx, hy, hz);
                var p7 = center + rot * new Vector3(hx, -hy, hz);

                var u0 = new Vector2(uv.xMin, uv.yMin);
                var u1 = new Vector2(uv.xMin, uv.yMax);
                var u2 = new Vector2(uv.xMax, uv.yMax);
                var u3 = new Vector2(uv.xMax, uv.yMin);

                AddQuad(p0, p1, p2, p3, u0, u1, u2, u3);
                AddQuad(p7, p6, p5, p4, u0, u1, u2, u3);
                AddQuad(p4, p5, p1, p0, u0, u1, u2, u3);
                AddQuad(p3, p2, p6, p7, u0, u1, u2, u3);
                AddQuad(p1, p5, p6, p2, u0, u1, u2, u3);
                AddQuad(p4, p0, p3, p7, u0, u1, u2, u3);
            }

            public void AddCylinder(Vector3 bottomCenter, float radiusBottom, float radiusTop, float height, int sides, Rect uv)
            {
                var u0 = new Vector2(uv.xMin, uv.yMin);
                var u1 = new Vector2(uv.xMin, uv.yMax);
                var u2 = new Vector2(uv.xMax, uv.yMax);
                var u3 = new Vector2(uv.xMax, uv.yMin);

                for (var i = 0; i < sides; i++)
                {
                    var a0 = i * (Mathf.PI * 2f / sides);
                    var a1 = (i + 1) * (Mathf.PI * 2f / sides);
                    var b0 = bottomCenter + new Vector3(Mathf.Sin(a0) * radiusBottom, 0f, Mathf.Cos(a0) * radiusBottom);
                    var b1 = bottomCenter + new Vector3(Mathf.Sin(a1) * radiusBottom, 0f, Mathf.Cos(a1) * radiusBottom);
                    var t0 = bottomCenter + new Vector3(Mathf.Sin(a0) * radiusTop, height, Mathf.Cos(a0) * radiusTop);
                    var t1 = bottomCenter + new Vector3(Mathf.Sin(a1) * radiusTop, height, Mathf.Cos(a1) * radiusTop);
                    AddQuad(b1, t1, t0, b0, u0, u1, u2, u3);
                }
            }

            /// <summary>UV'si metreyle ölçeklenen kutu: doku her yüzde aynı büyüklükte görünür, esnemez.</summary>
            public void AddBlock(Vector3 center, Vector3 size, Quaternion rot, float metersPerTile = StoneTile)
            {
                var h = size * 0.5f;
                // Aynı ölçüdeki komşu bloklar birbirinin kopyası gibi durmasın diye konuma göre kaydır.
                var shift = new Vector2(Mathf.Repeat(center.x * 0.37f + center.z * 0.61f, 1f), 0f);
                for (var axis = 0; axis < 3; axis++)
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    var n = Vector3.zero;
                    n[axis] = sign;
                    var up = axis == 1 ? Vector3.forward : Vector3.up;
                    var right = Vector3.Cross(up, n);
                    var hr = Mathf.Abs(Vector3.Dot(right, h));
                    var hu = Mathf.Abs(Vector3.Dot(up, h));
                    var c = Vector3.Scale(n, h);
                    var uv = new Vector2(hr, hu) * (2f / metersPerTile);
                    AddQuad(
                        center + rot * (c + right * hr - up * hu),
                        center + rot * (c + right * hr + up * hu),
                        center + rot * (c - right * hr + up * hu),
                        center + rot * (c - right * hr - up * hu),
                        shift, shift + new Vector2(0f, uv.y), shift + uv, shift + new Vector2(uv.x, 0f));
                }
            }

            /// <summary>
            /// Torna: (yarıçap, yükseklik) profilini Y ekseni etrafında çevirir. Profil aşağıdan yukarı verilirse dış yüz,
            /// yukarıdan aşağı verilirse iç yüz görünür. Yüzler düz gölgeli kalır (düşman modeliyle aynı low-poly dil).
            /// </summary>
            public void AddLathe(Vector3 origin, Quaternion rot, Vector2[] profile, int sides, float metersPerTile, Rect? cell = null)
            {
                var v = 0f;
                for (var p = 0; p + 1 < profile.Length; p++)
                {
                    var a = profile[p];
                    var b = profile[p + 1];
                    var v1 = v + Vector2.Distance(a, b) / metersPerTile;
                    var turns = Mathf.Max(1f, Mathf.Round(Mathf.PI * 2f * Mathf.Max(a.x, b.x) / metersPerTile));
                    for (var i = 0; i < sides; i++)
                    {
                        var a0 = i * 360f / sides;
                        var a1 = (i + 1) * 360f / sides;
                        var u0 = i * turns / sides;
                        var u1 = (i + 1) * turns / sides;
                        var uv = cell.HasValue
                            ? new[] { cell.Value.min, cell.Value.min, cell.Value.max, cell.Value.max }
                            : new[] { new Vector2(u1, v), new Vector2(u1, v1), new Vector2(u0, v1), new Vector2(u0, v) };
                        AddQuad(
                            origin + rot * RingPoint(a1, a.x, a.y),
                            origin + rot * RingPoint(a1, b.x, b.y),
                            origin + rot * RingPoint(a0, b.x, b.y),
                            origin + rot * RingPoint(a0, a.x, a.y),
                            uv[0], uv[1], uv[2], uv[3]);
                    }
                    v = v1;
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh
                {
                    name = name,
                    indexFormat = _verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                mesh.SetVertices(_verts);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents(); // normal map bunsuz yanlış aydınlanır
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>Taş dokusunun bir tekrarı kaç metre.</summary>
        public const float StoneTile = 2.4f;

        private static readonly Rect UnitUv = new Rect(0f, 0f, 1f, 1f);

        public static Vector3 RingPoint(float angleDeg, float radius, float y)
        {
            var r = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r) * radius, y, Mathf.Cos(r) * radius);
        }

        public static Mesh BuildSandFloor()
        {
            var mb = new MeshBuilder();
            var segments = 48;
            var radius = 7.8f;
            var center = Vector3.zero;
            var uvScale = 1f / 4.5f;
            var uvCenter = new Vector2(0.5f, 0.5f);

            for (var i = 0; i < segments; i++)
            {
                var a0 = i * (360f / segments);
                var a1 = (i + 1) * (360f / segments);
                var p0 = RingPoint(a0, radius, 0f);
                var p1 = RingPoint(a1, radius, 0f);
                var uv0 = new Vector2(p0.x * uvScale + 0.5f, p0.z * uvScale + 0.5f);
                var uv1 = new Vector2(p1.x * uvScale + 0.5f, p1.z * uvScale + 0.5f);
                mb.AddQuad(center, p0, p1, center, uvCenter, uv0, uv1, uvCenter);
            }
            // Kapı tünelinin zemini.
            var t0 = new Vector3(-2f, 0f, 7f);
            var t1 = new Vector3(2f, 0f, 12f);
            mb.AddQuad(t0, new Vector3(t0.x, 0f, t1.z), t1, new Vector3(t1.x, 0f, t0.z),
                new Vector2(t0.x, t0.z) * uvScale, new Vector2(t0.x, t1.z) * uvScale, new Vector2(t1.x, t1.z) * uvScale, new Vector2(t1.x, t0.z) * uvScale);
            return mb.ToMesh("ArenaSandMesh");
        }

        public static Mesh BuildSkyDome()
        {
            var mb = new MeshBuilder();
            var lonSteps = 32;
            var latSteps = 10;
            var radius = 92f;

            for (var lat = 0; lat < latSteps; lat++)
            {
                var t0 = lat / (float)latSteps;
                var t1 = (lat + 1) / (float)latSteps;
                var phi0 = Mathf.Lerp(-0.08f, Mathf.PI * 0.5f, t0);
                var phi1 = Mathf.Lerp(-0.08f, Mathf.PI * 0.5f, t1);

                var r0 = Mathf.Cos(phi0) * radius;
                var y0 = Mathf.Sin(phi0) * radius;
                var r1 = Mathf.Cos(phi1) * radius;
                var y1 = Mathf.Sin(phi1) * radius;

                for (var lon = 0; lon < lonSteps; lon++)
                {
                    var a0 = lon * (360f / lonSteps);
                    var a1 = (lon + 1) * (360f / lonSteps);
                    var u0 = lon / (float)lonSteps;
                    var u1 = (lon + 1) / (float)lonSteps;
                    var v0 = RingPoint(a0, r0, y0);
                    var v1 = RingPoint(a0, r1, y1);
                    var v2 = RingPoint(a1, r1, y1);
                    var v3 = RingPoint(a1, r0, y0);
                    mb.AddQuad(v0, v1, v2, v3, new Vector2(u0, t0), new Vector2(u0, t1), new Vector2(u1, t1), new Vector2(u1, t0));
                }
            }
            return mb.ToMesh("SkyDomeMesh");
        }

        /// <summary>Halka üstünde dikey yüz. inward: arenanın ortasına bakar.</summary>
        private static void AddRingWall(MeshBuilder mb, int i, int segments, float radius, float y0, float y1, bool inward = true)
        {
            var a0 = i * (360f / segments);
            var a1 = (i + 1) * (360f / segments);
            var turns = Mathf.Round(Mathf.PI * 2f * radius / StoneTile);
            var u0 = i * turns / segments;
            var u1 = (i + 1) * turns / segments;
            if (!inward)
            {
                (a0, a1) = (a1, a0);
                (u0, u1) = (u1, u0);
            }
            mb.AddQuad(RingPoint(a0, radius, y0), RingPoint(a0, radius, y1), RingPoint(a1, radius, y1), RingPoint(a1, radius, y0),
                new Vector2(u0, y0 / StoneTile), new Vector2(u0, y1 / StoneTile), new Vector2(u1, y1 / StoneTile), new Vector2(u1, y0 / StoneTile));
        }

        /// <summary>Halka üstünde yatay yüz, yukarı bakar.</summary>
        private static void AddRingFloor(MeshBuilder mb, int i, int segments, float r0, float r1, float y)
        {
            var a0 = i * (360f / segments);
            var a1 = (i + 1) * (360f / segments);
            var turns = Mathf.Round(Mathf.PI * 2f * r0 / StoneTile);
            var u0 = i * turns / segments;
            var u1 = (i + 1) * turns / segments;
            var v = (r1 - r0) / StoneTile;
            mb.AddQuad(RingPoint(a0, r0, y), RingPoint(a0, r1, y), RingPoint(a1, r1, y), RingPoint(a1, r0, y),
                new Vector2(u0, 0f), new Vector2(u0, v), new Vector2(u1, v), new Vector2(u1, 0f));
        }

        public static Mesh BuildAmphitheaterBowl()
        {
            var mb = new MeshBuilder();
            var segments = 48;
            var podiumRadius = 7.6f;
            var podiumHeight = 2.05f;
            var tiers = 7;
            var tierDepth = 1.12f;
            var tierRise = 0.72f;
            const float lip = 0.10f; // oturma sırasının öne taşan burnu: altına gölge düşürür, sıraları ayırır

            for (var i = 0; i < segments; i++)
            {
                var mid = (i + 0.5f) * (360f / segments);
                var isGate = Mathf.Abs(Mathf.DeltaAngle(mid, 0f)) < 15.5f;

                if (!isGate)
                {
                    AddRingWall(mb, i, segments, podiumRadius, 0f, podiumHeight);
                    AddRingWall(mb, i, segments, podiumRadius - 0.16f, 0f, 0.28f);
                    AddRingFloor(mb, i, segments, podiumRadius - 0.16f, podiumRadius, 0.28f);
                }

                var rStart = podiumRadius;
                var yBase = podiumHeight;
                for (var tier = 0; tier < tiers; tier++)
                {
                    var yTop = yBase + tierRise;
                    if (!(isGate && tier < 3))
                    {
                        AddRingWall(mb, i, segments, rStart, yBase, yTop - lip);
                        AddRingWall(mb, i, segments, rStart - lip, yTop - lip, yTop);
                        AddRingFloor(mb, i, segments, rStart - lip, rStart + tierDepth, yTop);
                    }
                    rStart += tierDepth;
                    yBase = yTop;
                }

                var walkwayOuter = 18.2f;
                AddRingFloor(mb, i, segments, rStart, walkwayOuter, yBase);
                AddRingWall(mb, i, segments, walkwayOuter, 0f, yBase + 4.9f, inward: false);
            }

            return mb.ToMesh("AmphitheaterBowlMesh");
        }

        public static Mesh BuildTrimAndStairs()
        {
            var mb = new MeshBuilder();
            var segments = 48;
            var podiumRadius = 7.6f;

            for (var i = 0; i < segments; i++)
            {
                var a0 = i * (360f / segments);
                var a1 = (i + 1) * (360f / segments);
                var mid = (a0 + a1) * 0.5f;
                var rot = Quaternion.Euler(0f, mid, 0f);
                var isGate = Mathf.Abs(Mathf.DeltaAngle(mid, 0f)) < 15.5f;

                if (!isGate)
                {
                    var railPos = RingPoint(mid, podiumRadius - 0.05f, 2.15f);
                    mb.AddBlock(railPos, new Vector3(1.01f, 0.24f, 0.52f), rot);

                    // Podyum duvarını bölen yarım payeler.
                    if (i % 2 == 0)
                    {
                        mb.AddBlock(RingPoint(a0, podiumRadius - 0.04f, 1.02f), new Vector3(0.34f, 2.04f, 0.26f), Quaternion.Euler(0f, a0, 0f));
                        mb.AddBlock(RingPoint(a0, podiumRadius - 0.08f, 1.90f), new Vector3(0.46f, 0.16f, 0.34f), Quaternion.Euler(0f, a0, 0f));
                        mb.AddBlock(RingPoint(a0, podiumRadius - 0.12f, 0.16f), new Vector3(0.48f, 0.32f, 0.40f), Quaternion.Euler(0f, a0, 0f));
                    }
                }

                if (i % 6 == 0 && !isGate)
                {
                    for (var s = 0; s < 14; s++)
                    {
                        var r = 7.72f + s * 0.56f;
                        var y = 2.10f + s * 0.36f;
                        mb.AddBlock(RingPoint(mid, r, y), new Vector3(0.92f, 0.22f, 0.58f), rot);
                    }
                }
            }

            return mb.ToMesh("AmphitheaterTrimMesh");
        }

        /// <summary>Kaideli, hafif şişkin gövdeli, başlıklı sütun.</summary>
        private static void AddColumn(MeshBuilder mb, Vector3 basePos, float r, float h)
        {
            mb.AddLathe(basePos, Quaternion.identity, new[]
            {
                new Vector2(r * 1.28f, 0f), new Vector2(r * 1.32f, h * 0.03f), new Vector2(r * 1.10f, h * 0.06f),
                new Vector2(r, h * 0.08f), new Vector2(r * 1.02f, h * 0.40f), new Vector2(r * 0.86f, h * 0.88f),
                new Vector2(r * 1.02f, h * 0.90f), new Vector2(r * 0.90f, h * 0.92f), new Vector2(r * 1.34f, h)
            }, 12, StoneTile * 0.8f);
        }

        public static Mesh BuildArchedColonnade()
        {
            var mb = new MeshBuilder();
            var count = 24;
            var radius = 16.0f;
            var baseY = 7.09f;
            var pillarH = 2.65f;
            var archRadius = 1.48f;

            for (var i = 0; i < count; i++)
            {
                var a0 = i * (360f / count);
                var a1 = (i + 1) * (360f / count);
                var mid = (a0 + a1) * 0.5f;
                var pPos = RingPoint(a0, radius, baseY);
                var pRot = Quaternion.Euler(0f, a0, 0f);

                mb.AddBlock(pPos + Vector3.up * 0.16f, new Vector3(0.86f, 0.32f, 0.86f), pRot);
                AddColumn(mb, pPos + Vector3.up * 0.32f, 0.32f, pillarH);
                mb.AddBlock(pPos + Vector3.up * (0.32f + pillarH + 0.14f), new Vector3(0.84f, 0.28f, 0.84f), pRot);

                var archCenter = RingPoint(mid, radius, baseY + 0.32f + pillarH + 0.22f);
                var archRot = Quaternion.Euler(0f, mid, 0f);
                var archSteps = 8;
                for (var k = 0; k < archSteps; k++)
                {
                    var angMid = ((k + 0.5f) / archSteps) * Mathf.PI;
                    var localCenter = new Vector3(Mathf.Cos(angMid) * archRadius, Mathf.Sin(angMid) * archRadius, 0f);
                    var segRot = archRot * Quaternion.Euler(0f, 0f, angMid * Mathf.Rad2Deg - 90f);
                    mb.AddBlock(archCenter + archRot * localCenter, new Vector3(0.68f, 0.55f, 0.72f), segRot);
                }

                var entPos = RingPoint(mid, radius, baseY + 4.82f);
                mb.AddBlock(entPos, new Vector3(4.35f, 0.62f, 1.05f), archRot);
                mb.AddBlock(entPos + Vector3.up * 0.48f, new Vector3(4.45f, 0.24f, 1.25f), archRot);

                for (var m = -1; m <= 1; m += 2)
                    mb.AddBlock(entPos + archRot * new Vector3(m * 1.05f, 0.92f, 0f), new Vector3(1.1f, 0.68f, 0.72f), archRot);
            }

            return mb.ToMesh("ColonnadeMesh");
        }

        public static void BuildGateAndTribune(out Mesh stoneMesh, out Mesh ironMesh, out Mesh goldMesh, out Mesh velvetMesh)
        {
            var stone = new MeshBuilder();
            var iron = new MeshBuilder();
            var gold = new MeshBuilder();
            var velvet = new MeshBuilder();

            var z = 7.65f;
            stone.AddBlock(new Vector3(-2.35f, 2.2f, z), new Vector3(1.65f, 4.4f, 1.6f), Quaternion.identity);
            stone.AddBlock(new Vector3(2.35f, 2.2f, z), new Vector3(1.65f, 4.4f, 1.6f), Quaternion.identity);
            stone.AddBlock(new Vector3(-2.35f, 4.55f, z), new Vector3(1.9f, 0.34f, 1.85f), Quaternion.identity);
            stone.AddBlock(new Vector3(2.35f, 4.55f, z), new Vector3(1.9f, 0.34f, 1.85f), Quaternion.identity);

            var gateArchCenter = new Vector3(0f, 2.6f, z);
            for (var k = 0; k < 10; k++)
            {
                var ang = ((k + 0.5f) / 10f) * Mathf.PI;
                var p = gateArchCenter + new Vector3(Mathf.Cos(ang) * 1.65f, Mathf.Sin(ang) * 1.45f, 0f);
                var r = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg - 90f);
                stone.AddBlock(p, new Vector3(0.62f, 0.72f, 1.45f), r);
            }
            stone.AddBlock(new Vector3(0f, 4.25f, z), new Vector3(4.1f, 0.75f, 1.55f), Quaternion.identity);

            stone.AddBlock(new Vector3(-1.9f, 2.1f, z + 2.3f), new Vector3(0.7f, 4.2f, 3.8f), Quaternion.identity);
            stone.AddBlock(new Vector3(1.9f, 2.1f, z + 2.3f), new Vector3(0.7f, 4.2f, 3.8f), Quaternion.identity);
            stone.AddBlock(new Vector3(0f, 4.2f, z + 2.3f), new Vector3(4.5f, 0.5f, 3.8f), Quaternion.identity);

            for (var x = -1.25f; x <= 1.26f; x += 0.36f)
                iron.AddCylinder(new Vector3(x, 0f, z - 0.15f), 0.04f, 0.04f, 3.85f, 8, UnitUv);
            iron.AddBox(new Vector3(0f, 1.15f, z - 0.15f), new Vector3(3.1f, 0.10f, 0.10f), Quaternion.identity, UnitUv);
            iron.AddBox(new Vector3(0f, 2.35f, z - 0.15f), new Vector3(3.1f, 0.10f, 0.10f), Quaternion.identity, UnitUv);
            iron.AddBox(new Vector3(0f, 2.0f, z + 4.1f), new Vector3(4.2f, 4.3f, 0.3f), Quaternion.identity, UnitUv);

            var tribuneZ = 9.0f;
            stone.AddBlock(new Vector3(0f, 4.7f, tribuneZ - 0.55f), new Vector3(6.8f, 0.55f, 2.8f), Quaternion.identity);
            stone.AddBlock(new Vector3(0f, 5.25f, tribuneZ - 1.75f), new Vector3(6.8f, 0.62f, 0.34f), Quaternion.identity);
            gold.AddBox(new Vector3(0f, 5.62f, tribuneZ - 1.75f), new Vector3(6.9f, 0.16f, 0.40f), Quaternion.identity, UnitUv);

            // Balkondan sarkan üç kumaş kavis (ortası bol, uçları toplu).
            for (var s = -1; s <= 1; s++)
            {
                const int steps = 10;
                for (var k = 0; k < steps; k++)
                {
                    var x0 = s * 1.7f + Mathf.Lerp(-0.85f, 0.85f, k / (float)steps);
                    var x1 = s * 1.7f + Mathf.Lerp(-0.85f, 0.85f, (k + 1) / (float)steps);
                    var d0 = 0.28f + 0.62f * Mathf.Sin(Mathf.PI * k / steps);
                    var d1 = 0.28f + 0.62f * Mathf.Sin(Mathf.PI * (k + 1) / steps);
                    var zTop = tribuneZ - 1.96f;
                    var zLow = tribuneZ - 2.02f - 0.05f * (k % 2);
                    var zLow1 = tribuneZ - 2.02f - 0.05f * ((k + 1) % 2);
                    velvet.AddQuad(new Vector3(x0, 5.56f - d0, zLow), new Vector3(x0, 5.56f, zTop), new Vector3(x1, 5.56f, zTop), new Vector3(x1, 5.56f - d1, zLow1),
                        new Vector2(x0, 0f), new Vector2(x0, 1f), new Vector2(x1, 1f), new Vector2(x1, 0f));
                    gold.AddQuad(new Vector3(x0, 5.50f - d0, zLow - 0.01f), new Vector3(x0, 5.57f - d0, zLow - 0.01f), new Vector3(x1, 5.57f - d1, zLow1 - 0.01f), new Vector3(x1, 5.50f - d1, zLow1 - 0.01f),
                        Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
                gold.AddBox(new Vector3(s * 1.7f - 0.85f, 5.36f, tribuneZ - 1.98f), new Vector3(0.16f, 0.40f, 0.10f), Quaternion.identity, UnitUv);
            }
            gold.AddBox(new Vector3(2.55f, 5.36f, tribuneZ - 1.98f), new Vector3(0.16f, 0.40f, 0.10f), Quaternion.identity, UnitUv);

            velvet.AddBox(new Vector3(0f, 5.55f, tribuneZ - 0.3f), new Vector3(1.1f, 1.25f, 0.9f), Quaternion.identity, UnitUv);
            gold.AddBox(new Vector3(0f, 6.28f, tribuneZ + 0.1f), new Vector3(1.18f, 0.38f, 0.14f), Quaternion.identity, UnitUv);

            for (var c = -1.5f; c <= 1.51f; c += 1.0f)
            {
                var cx = c * 1.95f;
                AddColumn(stone, new Vector3(cx, 4.98f, tribuneZ - 1.55f), 0.20f, 2.75f);
                gold.AddBox(new Vector3(cx, 7.82f, tribuneZ - 1.55f), new Vector3(0.56f, 0.18f, 0.56f), Quaternion.identity, UnitUv);
            }
            stone.AddBlock(new Vector3(0f, 8.05f, tribuneZ - 0.55f), new Vector3(7.1f, 0.45f, 3.0f), Quaternion.identity);
            gold.AddBox(new Vector3(0f, 8.38f, tribuneZ - 1.88f), new Vector3(7.2f, 0.20f, 0.30f), Quaternion.identity, UnitUv);
            gold.AddBox(new Vector3(-3.3f, 8.75f, tribuneZ - 1.85f), new Vector3(0.45f, 0.55f, 0.25f), Quaternion.identity, UnitUv);
            gold.AddBox(new Vector3(3.3f, 8.75f, tribuneZ - 1.85f), new Vector3(0.45f, 0.55f, 0.25f), Quaternion.identity, UnitUv);

            stoneMesh = stone.ToMesh("GateAndTribuneStoneMesh");
            ironMesh = iron.ToMesh("GateIronMesh");
            goldMesh = gold.ToMesh("TribuneGoldMesh");
            velvetMesh = velvet.ToMesh("TribuneVelvetMesh");
        }

        public static Mesh BuildVelariumAwnings(bool crimsonPass)
        {
            var mb = new MeshBuilder();
            var sails = 16;
            var rOuter = 16.3f;
            var rInner = 9.6f;
            var yOuter = 12.45f;
            var yInner = 10.95f;

            for (var i = 0; i < sails; i++)
            {
                if ((i % 2 == 0) != crimsonPass) continue;

                var a0 = i * (360f / sails) + 1.4f;
                var a1 = (i + 1) * (360f / sails) - 1.4f;
                var sub = 4;
                for (var s = 0; s < sub; s++)
                {
                    var t0 = s / (float)sub;
                    var t1 = (s + 1) / (float)sub;
                    var r0 = Mathf.Lerp(rOuter, rInner, t0);
                    var r1 = Mathf.Lerp(rOuter, rInner, t1);
                    var sag0 = Mathf.Sin(t0 * Mathf.PI) * 0.65f;
                    var sag1 = Mathf.Sin(t1 * Mathf.PI) * 0.65f;
                    var y0 = Mathf.Lerp(yOuter, yInner, t0) - sag0;
                    var y1 = Mathf.Lerp(yOuter, yInner, t1) - sag1;

                    mb.AddDoubleQuad(
                        RingPoint(a0, r0, y0),
                        RingPoint(a0, r1, y1),
                        RingPoint(a1, r1, y1),
                        RingPoint(a1, r0, y0),
                        new Vector2(0f, t0), new Vector2(0f, t1), new Vector2(1f, t1), new Vector2(1f, t0));
                }
            }

            return mb.ToMesh(crimsonPass ? "VelariumCrimsonMesh" : "VelariumCreamMesh");
        }

        public static Mesh BuildVelariumMasts()
        {
            var mb = new MeshBuilder();
            var masts = 16;
            for (var i = 0; i < masts; i++)
            {
                var angle = i * (360f / masts);
                var rot = Quaternion.Euler(0f, angle, 0f);
                mb.AddCylinder(RingPoint(angle, 16.5f, 11.4f), 0.14f, 0.10f, 3.1f, 8, UnitUv);
                mb.AddBox(RingPoint(angle, 13.0f, 12.1f), new Vector3(0.14f, 0.14f, 6.9f), rot * Quaternion.Euler(-12f, 0f, 0f), UnitUv);
            }
            return mb.ToMesh("VelariumMastsMesh");
        }

        public static Mesh BuildHorizonHills()
        {
            var mb = new MeshBuilder();
            var segments = 48;
            var innerR = 28f;
            var outerR = 72f;

            for (var i = 0; i < segments; i++)
            {
                var a0 = i * (360f / segments);
                var a1 = (i + 1) * (360f / segments);
                var h0 = 3.5f + Mathf.PerlinNoise(i * 0.25f, 1.7f) * 14f;
                var h1 = 3.5f + Mathf.PerlinNoise(((i + 1) % segments) * 0.25f, 1.7f) * 14f;

                var in0 = RingPoint(a0, innerR, -2.5f);
                var in1 = RingPoint(a1, innerR, -2.5f);
                var peak0 = RingPoint(a0, outerR, h0);
                var peak1 = RingPoint(a1, outerR, h1);
                mb.AddQuad(in0, peak0, peak1, in1, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }

            return mb.ToMesh("HorizonHillsMesh");
        }
    }
}
