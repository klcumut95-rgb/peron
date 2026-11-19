using System.Collections.Generic;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Üçgenlenmiş bir dünya katmanı: Xy = [x0,y0,x1,y1,...] yerel metre, Indices = üçgenler (CCW).</summary>
    public sealed class WorldMesh
    {
        public float[] Xy { get; }
        public int[] Indices { get; }
        public int VertexCount => Xy.Length / 2;

        public WorldMesh(float[] xy, int[] indices)
        {
            Xy = xy;
            Indices = indices;
        }
    }

    /// <summary>Kıyı halkaları; her halka [x0,y0,x1,y1,...], kapalı (son nokta tekrarlanmaz).</summary>
    public sealed class WorldRings
    {
        public float[][] Rings { get; }
        public WorldRings(float[][] rings) { Rings = rings; }
    }

    public readonly struct BuildingInstance
    {
        public readonly float X, Y, W, D, H, RotDeg;

        public BuildingInstance(float x, float y, float w, float d, float h, float rotDeg)
        {
            X = x; Y = y; W = w; D = d; H = h; RotDeg = rotDeg;
        }
    }

    public sealed class WorldData
    {
        public IReadOnlyDictionary<string, WorldMesh> Meshes { get; }
        public WorldRings CoastRings { get; }
        public BuildingInstance[] Buildings { get; }
        public TerrainMask Land { get; }

        public WorldData(IReadOnlyDictionary<string, WorldMesh> meshes, WorldRings coastRings,
            BuildingInstance[] buildings, TerrainMask land)
        {
            Meshes = meshes;
            CoastRings = coastRings;
            Buildings = buildings;
            Land = land;
        }
    }
}
