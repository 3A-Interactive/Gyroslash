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
            private readonly List<Vector3> _norms = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _tris = new List<int>();
            private bool _hasExplicitNormals;

            public void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
            {
                var i = _verts.Count;
                _verts.Add(v0);
                _verts.Add(v1);
                _verts.Add(v2);
                _verts.Add(v3);
                var n = Vector3.Cross(v1 - v0, v2 - v0).normalized;
                _norms.Add(n);
                _norms.Add(n);
                _norms.Add(n);
                _norms.Add(n);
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

            public void AddBakedMesh(Mesh source, Vector3 pos, Quaternion rot, float scale)
            {
                if (source == null) return;
                _hasExplicitNormals = true;
                var baseIdx = _verts.Count;
                var sv = source.vertices;
                var sn = source.normals;
                var su = source.uv;
                var hasNormals = sn != null && sn.Length == sv.Length;
                var hasUvs = su != null && su.Length == sv.Length;

                for (var i = 0; i < sv.Length; i++)
                {
                    _verts.Add(pos + rot * (sv[i] * scale));
                    _norms.Add(hasNormals ? (rot * sn[i]).normalized : Vector3.up);
                    _uvs.Add(hasUvs ? su[i] : Vector2.zero);
                }

                for (var sub = 0; sub < source.subMeshCount; sub++)
                {
                    var tris = source.GetTriangles(sub);
                    for (var t = 0; t < tris.Length; t++)
                        _tris.Add(baseIdx + tris[t]);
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
                if (_hasExplicitNormals)
                    mesh.SetNormals(_norms);
                else
                    mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static readonly Rect UnitUv = new Rect(0f, 0f, 1f, 1f);

        private static Vector3 RingPoint(float angleDeg, float radius, float y)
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
            var uvScale = 0.22f;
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
                    var v0 = RingPoint(a0, r0, y0);
                    var v1 = RingPoint(a0, r1, y1);
                    var v2 = RingPoint(a1, r1, y1);
                    var v3 = RingPoint(a1, r0, y0);
                    mb.AddQuad(v0, v1, v2, v3, new Vector2(0f, t0), new Vector2(0f, t1), new Vector2(1f, t1), new Vector2(1f, t0));
                }
            }
            return mb.ToMesh("SkyDomeMesh");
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

            for (var i = 0; i < segments; i++)
            {
                var a0 = i * (360f / segments);
                var a1 = (i + 1) * (360f / segments);
                var mid = (a0 + a1) * 0.5f;
                var isGate = Mathf.Abs(Mathf.DeltaAngle(mid, 0f)) < 15.5f;

                if (!isGate)
                {
                    var b0 = RingPoint(a0, podiumRadius, 0f);
                    var b1 = RingPoint(a1, podiumRadius, 0f);
                    var t0 = RingPoint(a0, podiumRadius, podiumHeight);
                    var t1 = RingPoint(a1, podiumRadius, podiumHeight);
                    mb.AddQuad(b0, t0, t1, b1, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1.2f, 1f), new Vector2(1.2f, 0f));

                    var plinth0 = RingPoint(a0, podiumRadius - 0.16f, 0f);
                    var plinth1 = RingPoint(a1, podiumRadius - 0.16f, 0f);
                    var plinthTop0 = RingPoint(a0, podiumRadius - 0.16f, 0.28f);
                    var plinthTop1 = RingPoint(a1, podiumRadius - 0.16f, 0.28f);
                    mb.AddQuad(plinth0, plinthTop0, plinthTop1, plinth1, Vector2.zero, Vector2.up * 0.2f, new Vector2(1.2f, 0.2f), new Vector2(1.2f, 0f));
                    mb.AddQuad(plinthTop0, RingPoint(a0, podiumRadius, 0.28f), RingPoint(a1, podiumRadius, 0.28f), plinthTop1, Vector2.zero, Vector2.up * 0.2f, new Vector2(1.2f, 0.2f), new Vector2(1.2f, 0f));
                }

                var rStart = podiumRadius;
                var yBase = podiumHeight;
                for (var tier = 0; tier < tiers; tier++)
                {
                    var yTop = yBase + tierRise;
                    var rEnd = rStart + tierDepth;

                    if (!(isGate && tier < 3))
                    {
                        var riserB0 = RingPoint(a0, rStart, yBase);
                        var riserB1 = RingPoint(a1, rStart, yBase);
                        var riserT0 = RingPoint(a0, rStart, yTop);
                        var riserT1 = RingPoint(a1, rStart, yTop);
                        mb.AddQuad(riserB0, riserT0, riserT1, riserB1, Vector2.zero, Vector2.up * 0.5f, new Vector2(1.2f, 0.5f), new Vector2(1.2f, 0f));

                        var seat0 = RingPoint(a0, rStart, yTop);
                        var seat1 = RingPoint(a0, rEnd, yTop);
                        var seat2 = RingPoint(a1, rEnd, yTop);
                        var seat3 = RingPoint(a1, rStart, yTop);
                        mb.AddQuad(seat0, seat1, seat2, seat3, Vector2.zero, Vector2.up * 0.7f, new Vector2(1.2f, 0.7f), new Vector2(1.2f, 0f));
                    }

                    rStart = rEnd;
                    yBase = yTop;
                }

                var walkwayOuter = 18.2f;
                mb.AddQuad(
                    RingPoint(a0, rStart, yBase),
                    RingPoint(a0, walkwayOuter, yBase),
                    RingPoint(a1, walkwayOuter, yBase),
                    RingPoint(a1, rStart, yBase),
                    Vector2.zero, Vector2.up, new Vector2(1.4f, 1f), new Vector2(1.4f, 0f));

                mb.AddQuad(
                    RingPoint(a1, walkwayOuter, 0f),
                    RingPoint(a1, walkwayOuter, yBase + 4.9f),
                    RingPoint(a0, walkwayOuter, yBase + 4.9f),
                    RingPoint(a0, walkwayOuter, 0f),
                    Vector2.zero, Vector2.up * 4f, new Vector2(1.8f, 4f), new Vector2(1.8f, 0f));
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
                    mb.AddBox(railPos, new Vector3(1.12f, 0.24f, 0.52f), rot, new Rect(0f, 0f, 1f, 0.3f));
                }

                if (i % 6 == 0 && !isGate)
                {
                    for (var s = 0; s < 14; s++)
                    {
                        var r = 7.72f + s * 0.56f;
                        var y = 2.10f + s * 0.36f;
                        mb.AddBox(RingPoint(mid, r, y), new Vector3(0.92f, 0.22f, 0.58f), rot, new Rect(0f, 0f, 0.8f, 0.3f));
                    }
                }
            }

            return mb.ToMesh("AmphitheaterTrimMesh");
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

                mb.AddBox(pPos + Vector3.up * 0.16f, new Vector3(0.86f, 0.32f, 0.86f), pRot, UnitUv);
                mb.AddCylinder(pPos + Vector3.up * 0.32f, 0.34f, 0.29f, pillarH, 10, UnitUv);
                mb.AddBox(pPos + Vector3.up * (0.32f + pillarH + 0.14f), new Vector3(0.84f, 0.28f, 0.84f), pRot, UnitUv);

                var archCenter = RingPoint(mid, radius, baseY + 0.32f + pillarH + 0.22f);
                var archRot = Quaternion.Euler(0f, mid, 0f);
                var archSteps = 8;
                for (var k = 0; k < archSteps; k++)
                {
                    var angMid = ((k + 0.5f) / archSteps) * Mathf.PI;
                    var localCenter = new Vector3(Mathf.Cos(angMid) * archRadius, Mathf.Sin(angMid) * archRadius, 0f);
                    var segRot = archRot * Quaternion.Euler(0f, 0f, angMid * Mathf.Rad2Deg - 90f);
                    mb.AddBox(archCenter + archRot * localCenter, new Vector3(0.68f, 0.55f, 0.72f), segRot, new Rect(0f, 0f, 0.6f, 0.6f));
                }

                var entPos = RingPoint(mid, radius, baseY + 4.82f);
                mb.AddBox(entPos, new Vector3(4.35f, 0.62f, 1.05f), archRot, new Rect(0f, 0f, 2f, 0.5f));
                mb.AddBox(entPos + Vector3.up * 0.48f, new Vector3(4.45f, 0.24f, 1.25f), archRot, new Rect(0f, 0f, 2f, 0.3f));

                for (var m = -1; m <= 1; m += 2)
                    mb.AddBox(entPos + archRot * new Vector3(m * 1.05f, 0.92f, 0f), new Vector3(1.1f, 0.68f, 0.72f), archRot, UnitUv);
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
            stone.AddBox(new Vector3(-2.35f, 2.2f, z), new Vector3(1.65f, 4.4f, 1.6f), Quaternion.identity, UnitUv);
            stone.AddBox(new Vector3(2.35f, 2.2f, z), new Vector3(1.65f, 4.4f, 1.6f), Quaternion.identity, UnitUv);
            stone.AddBox(new Vector3(-2.35f, 4.55f, z), new Vector3(1.9f, 0.34f, 1.85f), Quaternion.identity, UnitUv);
            stone.AddBox(new Vector3(2.35f, 4.55f, z), new Vector3(1.9f, 0.34f, 1.85f), Quaternion.identity, UnitUv);

            var gateArchCenter = new Vector3(0f, 2.6f, z);
            for (var k = 0; k < 10; k++)
            {
                var ang = ((k + 0.5f) / 10f) * Mathf.PI;
                var p = gateArchCenter + new Vector3(Mathf.Cos(ang) * 1.65f, Mathf.Sin(ang) * 1.45f, 0f);
                var r = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg - 90f);
                stone.AddBox(p, new Vector3(0.62f, 0.72f, 1.45f), r, new Rect(0f, 0f, 0.6f, 0.6f));
            }
            stone.AddBox(new Vector3(0f, 4.25f, z), new Vector3(4.1f, 0.75f, 1.55f), Quaternion.identity, new Rect(0f, 0f, 2f, 0.5f));

            stone.AddBox(new Vector3(-1.9f, 2.1f, z + 2.3f), new Vector3(0.7f, 4.2f, 3.8f), Quaternion.identity, UnitUv);
            stone.AddBox(new Vector3(1.9f, 2.1f, z + 2.3f), new Vector3(0.7f, 4.2f, 3.8f), Quaternion.identity, UnitUv);
            stone.AddBox(new Vector3(0f, 4.2f, z + 2.3f), new Vector3(4.5f, 0.5f, 3.8f), Quaternion.identity, UnitUv);

            for (var x = -1.25f; x <= 1.26f; x += 0.36f)
                iron.AddCylinder(new Vector3(x, 0f, z - 0.15f), 0.04f, 0.04f, 3.85f, 8, UnitUv);
            iron.AddBox(new Vector3(0f, 1.15f, z - 0.15f), new Vector3(3.1f, 0.10f, 0.10f), Quaternion.identity, UnitUv);
            iron.AddBox(new Vector3(0f, 2.35f, z - 0.15f), new Vector3(3.1f, 0.10f, 0.10f), Quaternion.identity, UnitUv);
            iron.AddBox(new Vector3(0f, 2.0f, z + 4.1f), new Vector3(4.2f, 4.3f, 0.3f), Quaternion.identity, UnitUv);

            var tribuneZ = 9.0f;
            stone.AddBox(new Vector3(0f, 4.7f, tribuneZ - 0.55f), new Vector3(6.8f, 0.55f, 2.8f), Quaternion.identity, new Rect(0f, 0f, 3f, 0.5f));
            stone.AddBox(new Vector3(0f, 5.25f, tribuneZ - 1.75f), new Vector3(6.8f, 0.62f, 0.34f), Quaternion.identity, new Rect(0f, 0f, 3f, 0.4f));
            gold.AddBox(new Vector3(0f, 5.62f, tribuneZ - 1.75f), new Vector3(6.9f, 0.16f, 0.40f), Quaternion.identity, UnitUv);

            velvet.AddBox(new Vector3(0f, 4.88f, tribuneZ - 1.94f), new Vector3(3.4f, 1.15f, 0.08f), Quaternion.identity, UnitUv);
            gold.AddBox(new Vector3(0f, 4.32f, tribuneZ - 1.95f), new Vector3(3.5f, 0.12f, 0.10f), Quaternion.identity, UnitUv);

            velvet.AddBox(new Vector3(0f, 5.55f, tribuneZ - 0.3f), new Vector3(1.1f, 1.25f, 0.9f), Quaternion.identity, UnitUv);
            gold.AddBox(new Vector3(0f, 6.28f, tribuneZ + 0.1f), new Vector3(1.18f, 0.38f, 0.14f), Quaternion.identity, UnitUv);

            for (var c = -1.5f; c <= 1.51f; c += 1.0f)
            {
                var cx = c * 1.95f;
                stone.AddCylinder(new Vector3(cx, 4.98f, tribuneZ - 1.55f), 0.20f, 0.17f, 2.75f, 10, UnitUv);
                gold.AddBox(new Vector3(cx, 7.82f, tribuneZ - 1.55f), new Vector3(0.56f, 0.18f, 0.56f), Quaternion.identity, UnitUv);
            }
            stone.AddBox(new Vector3(0f, 8.05f, tribuneZ - 0.55f), new Vector3(7.1f, 0.45f, 3.0f), Quaternion.identity, new Rect(0f, 0f, 3f, 0.4f));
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

        public static Mesh BuildBakedCrowdGroup(Mesh[] poseMeshes, int groupIndex, int groupCount)
        {
            var mb = new MeshBuilder();
            var segments = 48;
            var tiers = 7;
            var spectatorId = 0;

            for (var tier = 0; tier < tiers; tier++)
            {
                var r = 8.42f + tier * 1.12f;
                var y = 2.75f + tier * 0.72f;
                var countOnTier = 30 + tier * 2;

                for (var j = 0; j < countOnTier; j++)
                {
                    var angle = (j + (tier % 2) * 0.5f) * (360f / countOnTier);
                    if (tier < 3 && Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 17f) continue;

                    var sectorFloat = angle / (360f / segments);
                    var nearestStair = Mathf.Round(sectorFloat / 6f) * 6f;
                    if (Mathf.Abs(sectorFloat - nearestStair) < 0.42f) continue;

                    if (spectatorId % groupCount == groupIndex)
                    {
                        var jitter = ((spectatorId * 73) % 100) * 0.002f - 0.1f;
                        var pos = RingPoint(angle + jitter * 8f, r + jitter, y);
                        var rot = Quaternion.Euler(0f, angle + 180f + ((spectatorId * 19) % 16 - 8), 0f);
                        var pose = poseMeshes[spectatorId % poseMeshes.Length];
                        var scale = 0.88f + ((spectatorId * 37) % 10) * 0.014f;
                        mb.AddBakedMesh(pose, pos, rot, scale);
                    }
                    spectatorId++;
                }
            }

            for (var k = -3; k <= 3; k++)
            {
                if (k == 0) continue;
                if (spectatorId % groupCount == groupIndex)
                {
                    var pos = new Vector3(k * 0.82f, 4.98f, 8.2f + (k % 2) * 0.3f);
                    var pose = poseMeshes[spectatorId % poseMeshes.Length];
                    mb.AddBakedMesh(pose, pos, Quaternion.Euler(0f, 180f, 0f), 0.94f);
                }
                spectatorId++;
            }

            return mb.ToMesh($"BakedCrowdGroup_{groupIndex}");
        }

        public static Mesh BuildSculptedCrowdGroup(int groupIndex, int groupCount)
        {
            var mb = new MeshBuilder();
            var segments = 48;
            var tiers = 7;
            var spectatorId = 0;

            for (var tier = 0; tier < tiers; tier++)
            {
                var r = 8.42f + tier * 1.12f;
                var y = 2.75f + tier * 0.72f;
                var countOnTier = 32 + tier * 2;

                for (var j = 0; j < countOnTier; j++)
                {
                    var angle = (j + (tier % 2) * 0.5f) * (360f / countOnTier);
                    if (tier < 3 && Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 17f) continue;

                    var sectorFloat = angle / (360f / segments);
                    var nearestStair = Mathf.Round(sectorFloat / 6f) * 6f;
                    if (Mathf.Abs(sectorFloat - nearestStair) < 0.42f) continue;

                    if (spectatorId % groupCount == groupIndex)
                    {
                        var jitter = ((spectatorId * 73) % 100) * 0.002f - 0.1f;
                        var pos = RingPoint(angle + jitter * 8f, r + jitter, y);
                        var rot = Quaternion.Euler(0f, angle + 180f, 0f);
                        AddSculptedSpectator(mb, pos, rot, spectatorId);
                    }
                    spectatorId++;
                }
            }

            return mb.ToMesh($"SculptedCrowdGroup_{groupIndex}");
        }

        private static void AddSculptedSpectator(MeshBuilder mb, Vector3 basePos, Quaternion rot, int seed)
        {
            var tunicUv = AtlasCell(seed % 8);
            var skinUv = AtlasCell(8 + (seed / 3) % 4);
            var hairUv = AtlasCell(12 + (seed / 5) % 4);
            var scale = 0.92f + ((seed * 37) % 10) * 0.015f;

            mb.AddCylinder(basePos, 0.25f * scale, 0.18f * scale, 0.72f * scale, 8, tunicUv);
            mb.AddCylinder(basePos + Vector3.up * (0.72f * scale), 0.11f * scale, 0.12f * scale, 0.24f * scale, 8, skinUv);
            mb.AddCylinder(basePos + Vector3.up * (0.94f * scale), 0.13f * scale, 0.08f * scale, 0.08f * scale, 8, hairUv);

            var armRotL = rot * Quaternion.Euler((seed % 3) != 0 ? -145f : -40f, 0f, 18f);
            var armRotR = rot * Quaternion.Euler((seed % 2) == 0 ? -150f : -45f, 0f, -18f);
            var leftAnchor = basePos + rot * new Vector3(-0.22f * scale, 0.64f * scale, 0f);
            var rightAnchor = basePos + rot * new Vector3(0.22f * scale, 0.64f * scale, 0f);

            mb.AddBox(leftAnchor + armRotL * new Vector3(0f, -0.20f * scale, 0f), new Vector3(0.10f, 0.40f, 0.10f) * scale, armRotL, tunicUv);
            mb.AddBox(rightAnchor + armRotR * new Vector3(0f, -0.20f * scale, 0f), new Vector3(0.10f, 0.40f, 0.10f) * scale, armRotR, tunicUv);
        }

        private static Rect AtlasCell(int index)
        {
            var col = index % 4;
            var row = index / 4;
            var pad = 0.06f;
            return new Rect(col * 0.25f + pad, row * 0.25f + pad, 0.25f - pad * 2f, 0.25f - pad * 2f);
        }
    }
}
