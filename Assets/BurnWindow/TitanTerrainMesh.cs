using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    internal sealed class TitanTerrainMesh
    {
        private const float StartZ = -480f;
        private const float RowSpacing = 3.5f;
        private const int TileWidth = 64;
        private const int TileLength = 96;
        private static readonly float[] ShadowDistances = { 8f, 18f, 37f, 72f, 138f };

        private readonly float[] xPositions;
        private readonly int rows;
        private readonly float[] heights;
        private readonly Color32[] material;

        internal TitanTerrainMesh(TitanTerrain terrain, float finish)
        {
            var positiveX = new List<float> { 0f };
            while (positiveX[^1] < 2220f)
            {
                float x = positiveX[^1];
                float spacing = Mathf.SmoothStep(3.5f, 17f, Mathf.InverseLerp(560f, 1460f, x));
                positiveX.Add(x + spacing);
            }

            xPositions = new float[positiveX.Count * 2 - 1];
            int center = positiveX.Count - 1;
            for (int column = 0; column < xPositions.Length; column++)
                xPositions[column] = Mathf.Sign(column - center) * positiveX[Mathf.Abs(column - center)];

            rows = Mathf.CeilToInt((finish + 1450f - StartZ) / RowSpacing) + 1;
            heights = new float[xPositions.Length * rows];
            material = new Color32[heights.Length];
            for (int row = 0; row < rows; row++)
            {
                float z = StartZ + row * RowSpacing;
                for (int column = 0; column < xPositions.Length; column++)
                {
                    int index = Index(column, row);
                    heights[index] = terrain.SampleGround(xPositions[column], z, out float stone, out float wet);
                    material[index] = new Color32(ToByte(stone), 0, ToByte(wet), 255);
                }
            }
            BakeSunVisibility(new Vector2(terrain.Sun.x, terrain.Sun.z).normalized,
                terrain.IsDuneSea ? .29f : terrain.Sun.y / new Vector2(terrain.Sun.x, terrain.Sun.z).magnitude);
        }

        internal void CreateTiles(Transform parent, Material sediment)
        {
            for (int row = 0; row < rows - 1; row += TileLength)
            {
                for (int column = 0; column < xPositions.Length - 1; column += TileWidth)
                    CreateTile(column, row, parent, sediment);
            }
        }

        private void CreateTile(int firstColumn, int firstRow, Transform parent, Material sediment)
        {
            int columns = Mathf.Min(TileWidth + 1, xPositions.Length - firstColumn);
            int length = Mathf.Min(TileLength + 1, rows - firstRow);
            var vertices = new Vector3[columns * length];
            var normals = new Vector3[vertices.Length];
            var colors = new Color32[vertices.Length];
            var triangles = new int[(columns - 1) * (length - 1) * 6];
            int face = 0;
            for (int row = 0; row < length; row++)
            {
                int zIndex = firstRow + row;
                float z = StartZ + zIndex * RowSpacing;
                for (int column = 0; column < columns; column++)
                {
                    int xIndex = firstColumn + column;
                    int source = Index(xIndex, zIndex);
                    int index = row * columns + column;
                    vertices[index] = new Vector3(xPositions[xIndex], heights[source], z);
                    normals[index] = Normal(xIndex, zIndex);
                    colors[index] = material[source];
                    if (column == columns - 1 || row == length - 1)
                        continue;

                    // Choose the flatter diagonal in each cell to avoid repeating triangle ridges.
                    float rising = Mathf.Abs(heights[source + 1] - heights[Index(xIndex, zIndex + 1)]);
                    float falling = Mathf.Abs(heights[source] - heights[Index(xIndex + 1, zIndex + 1)]);
                    bool risingDiagonal = rising <= falling;
                    int nextRow = index + columns;
                    triangles[face++] = index;
                    triangles[face++] = nextRow;
                    triangles[face++] = risingDiagonal ? index + 1 : nextRow + 1;
                    triangles[face++] = risingDiagonal ? index + 1 : index;
                    triangles[face++] = risingDiagonal ? nextRow : nextRow + 1;
                    triangles[face++] = risingDiagonal ? nextRow + 1 : index + 1;
                }
            }

            var mesh = new Mesh
            {
                name = $"Terrain tile {firstColumn / TileWidth}, {firstRow / TileLength}",
                vertices = vertices,
                normals = normals,
                colors32 = colors,
                triangles = triangles
            };
            mesh.UploadMeshData(true);
            MeshRenderer renderer = TitanGeometry.Model(mesh.name, parent, mesh, sediment);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Vector3 Normal(int column, int row)
        {
            // A shared grid gives both sides of every tile boundary identical vertex normals.
            int left = Mathf.Max(0, column - 1);
            int right = Mathf.Min(xPositions.Length - 1, column + 1);
            int behind = Mathf.Max(0, row - 1);
            int ahead = Mathf.Min(rows - 1, row + 1);
            float dx = (heights[Index(right, row)] - heights[Index(left, row)]) / (xPositions[right] - xPositions[left]);
            float dz = (heights[Index(column, ahead)] - heights[Index(column, behind)]) / ((ahead - behind) * RowSpacing);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        private void BakeSunVisibility(Vector2 towardSun, float sunSlope)
        {
            var probes = new (int Column, int RowOffset, float Across, float Along)[ShadowDistances.Length];
            for (int column = 0; column < xPositions.Length; column++)
            {
                for (int i = 0; i < probes.Length; i++)
                {
                    float x = Mathf.Clamp(xPositions[column] + towardSun.x * ShadowDistances[i], xPositions[0], xPositions[^1]);
                    int right = Array.BinarySearch(xPositions, x);
                    if (right < 0)
                        right = ~right;
                    int left = Mathf.Clamp(right - 1, 0, xPositions.Length - 2);
                    float rowOffset = towardSun.y * ShadowDistances[i] / RowSpacing;
                    probes[i] = (left, Mathf.FloorToInt(rowOffset),
                        Mathf.InverseLerp(xPositions[left], xPositions[left + 1], x), rowOffset % 1f);
                }

                for (int row = 0; row < rows; row++)
                {
                    int index = Index(column, row);
                    float horizon = 0f;
                    for (int i = 0; i < probes.Length; i++)
                    {
                        var probe = probes[i];
                        int fromRow = row + probe.RowOffset;
                        if (fromRow >= rows - 1)
                            break;
                        int near = Index(probe.Column, fromRow);
                        int far = near + xPositions.Length;
                        float elevation = Mathf.Lerp(Mathf.Lerp(heights[near], heights[near + 1], probe.Across),
                            Mathf.Lerp(heights[far], heights[far + 1], probe.Across), probe.Along);
                        horizon = Mathf.Max(horizon, (elevation - heights[index]) / ShadowDistances[i]);
                    }

                    // A broad angular penumbra represents sunlight scattered through the haze.
                    material[index].g = ToByte(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sunSlope - .16f, sunSlope + .16f, horizon)));
                }
            }
        }

        private int Index(int column, int row) => row * xPositions.Length + column;
        private static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
    }
}
