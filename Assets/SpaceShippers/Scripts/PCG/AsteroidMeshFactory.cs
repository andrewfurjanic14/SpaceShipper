using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts.PCG
{
    public static class AsteroidMeshFactory
    {
        public static List<Mesh> CreateMeshVariantPool(
            int variantCount,
            float baseRadius,
            int lonSegments,
            int latSegments,
            float noiseScale,
            float noiseAmplitude,
            int baseSeed)
        {
            var meshes = new List<Mesh>(variantCount);
            var rng = new System.Random(baseSeed);

            for (int v = 0; v < variantCount; v++)
            {
                int seedOffset = rng.Next(-10000, 10000);
                meshes.Add(BuildAsteroidMesh(
                    $"ProceduralAsteroid_{v}",
                    baseRadius,
                    lonSegments,
                    latSegments,
                    noiseScale,
                    noiseAmplitude,
                    seedOffset));
            }

            return meshes;
        }

        private static Mesh BuildAsteroidMesh(
            string meshName,
            float radius,
            int lonSegments,
            int latSegments,
            float noiseScale,
            float amplitude,
            int seedOffset)
        {
            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt16
            };

            int vertCount = (lonSegments + 1) * (latSegments + 1);
            var vertices = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];

            int idx = 0;
            for (int lat = 0; lat <= latSegments; lat++)
            {
                float v = (float)lat / latSegments;
                float latAngle = Mathf.PI * v;
                float sinLat = Mathf.Sin(latAngle);
                float cosLat = Mathf.Cos(latAngle);

                for (int lon = 0; lon <= lonSegments; lon++)
                {
                    float u = (float)lon / lonSegments;
                    float lonAngle = 2f * Mathf.PI * u;

                    var dir = new Vector3(
                        Mathf.Cos(lonAngle) * sinLat,
                        cosLat,
                        Mathf.Sin(lonAngle) * sinLat);

                    // 3D-ish noise blend to reduce polar/seam pinching
                    float n1 = Mathf.PerlinNoise(
                        (dir.x + dir.z * 0.5f + seedOffset) * noiseScale,
                        (dir.y + dir.z * 0.5f + seedOffset) * noiseScale);
                    float n2 = Mathf.PerlinNoise(
                        (dir.z - dir.x * 0.5f + seedOffset * 1.37f) * noiseScale * 1.8f,
                        (dir.y - dir.x * 0.5f + seedOffset * 1.37f) * noiseScale * 1.8f);

                    float combined = ((n1 * 0.65f + n2 * 0.35f) * 2f - 1f);
                    float displacedRadius = Mathf.Max(0.15f * radius, radius + combined * amplitude);

                    // Slight organic elongation/squashing per variant
                    var stretch = new Vector3(
                        1f + Mathf.Sin(seedOffset + 1.1f) * 0.2f,
                        1f + Mathf.Cos(seedOffset + 2.3f) * 0.2f,
                        1f + Mathf.Sin(seedOffset + 3.7f) * 0.2f);

                    vertices[idx] = Vector3.Scale(dir * displacedRadius, stretch);
                    uvs[idx] = new Vector2(u, v);
                    idx++;
                }
            }

            int triCount = lonSegments * latSegments * 6;
            var triangles = new int[triCount];
            int t = 0;

            for (int lat = 0; lat < latSegments; lat++)
            {
                for (int lon = 0; lon < lonSegments; lon++)
                {
                    int current = lat * (lonSegments + 1) + lon;
                    int next = current + 1;
                    int bottomCurrent = current + (lonSegments + 1);
                    int bottomNext = bottomCurrent + 1;

                    triangles[t++] = current;
                    triangles[t++] = next;
                    triangles[t++] = bottomCurrent;

                    triangles[t++] = next;
                    triangles[t++] = bottomNext;
                    triangles[t++] = bottomCurrent;
                }
            }

            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}