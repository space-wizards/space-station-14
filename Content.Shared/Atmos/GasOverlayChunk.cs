using System.Runtime.CompilerServices;
using Content.Shared.Atmos.EntitySystems;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using static Content.Shared.Atmos.EntitySystems.SharedGasTileOverlaySystem;

namespace Content.Shared.Atmos
{
    [Flags]
    public enum GasOverlayChunkFlags : byte
    {
        None = 0,
        Computed = 1 << 0,
        HasFire = 1 << 1,
        HasVisibleGas = 1 << 2,
        HasVacuum = 1 << 3,
        HasHeatBlur = 1 << 4,
        HasDangerousTemp = 1 << 5,
    }

    [Serializable, NetSerializable]
    [Access(typeof(SharedGasTileOverlaySystem))]
    public sealed class GasOverlayChunk
    {
        public const float HeatBlurMinTempK = 300f;
        public const float DangerousTempWaterFreezeK = 273.15f;
        public const float DangerousTempHeatStartK = 323.15f;

        /// <summary>
        ///     The index of this chunk
        /// </summary>
        public readonly Vector2i Index;
        public readonly Vector2i Origin;

        public GasOverlayData[] TileData = new GasOverlayData[ChunkSize * ChunkSize];

        [NonSerialized]
        public GameTick LastUpdate;

        [NonSerialized]
        private GasOverlayChunkFlags _renderFlags;

        public GasOverlayChunk(Vector2i index)
        {
            Index = index;
            Origin = Index * ChunkSize;
        }

        public GasOverlayChunk(GasOverlayChunk data)
        {
            Index = data.Index;
            Origin = data.Origin;

            // This does not clone the opacity array. However, this chunk cloning is only used by the client,
            // which never modifies that directly. So this should be fine.
            Array.Copy(data.TileData, TileData, data.TileData.Length);
        }

        public void InvalidateRenderFlags()
        {
            _renderFlags = GasOverlayChunkFlags.None;
        }

        [Access(typeof(SharedGasTileOverlaySystem), Other = AccessPermissions.ReadExecute)]
        public GasOverlayChunkFlags GetRenderFlags()
        {
            if ((_renderFlags & GasOverlayChunkFlags.Computed) != 0)
                return _renderFlags;

            var flags = GasOverlayChunkFlags.Computed;
            var tiles = TileData;
            for (var i = 0; i < tiles.Length; i++)
            {
                ref readonly var tile = ref tiles[i];
                if (tile.Opacity == null && tile.FireState == 0 && tile.ByteGasTemperature.Value == 0)
                    continue;

                if (tile.FireState != 0)
                    flags |= GasOverlayChunkFlags.HasFire;

                var tempVal = tile.ByteGasTemperature.Value;
                if (tempVal == ThermalByte.StateVacuum)
                {
                    flags |= GasOverlayChunkFlags.HasVacuum | GasOverlayChunkFlags.HasDangerousTemp;
                }
                else if (tempVal <= ThermalByte.TempResolution)
                {
                    var tempK = tempVal * ThermalByte.TempDegreeResolution;
                    if (tempK > HeatBlurMinTempK)
                        flags |= GasOverlayChunkFlags.HasHeatBlur;

                    if (tempK < DangerousTempWaterFreezeK || tempK >= DangerousTempHeatStartK)
                        flags |= GasOverlayChunkFlags.HasDangerousTemp;
                }
#if DEBUG
                else if (tempVal is ThermalByte.ReservedFuture0 or ThermalByte.ReservedFuture1 or ThermalByte.ReservedFuture2)
                {
                    flags |= GasOverlayChunkFlags.HasDangerousTemp;
                }
#endif

                if ((flags & GasOverlayChunkFlags.HasVisibleGas) == 0 && tile.Opacity != null)
                {
                    var op = tile.Opacity;
                    for (var g = 0; g < op.Length; g++)
                    {
                        if (op[g] > 0)
                        {
                            flags |= GasOverlayChunkFlags.HasVisibleGas;
                            break;
                        }
                    }
                }
            }

            _renderFlags = flags;
            return flags;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Access(typeof(SharedGasTileOverlaySystem), Other = AccessPermissions.ReadExecute)]
        public bool Intersects(Box2i localBounds)
        {
            return Origin.X <= localBounds.Right
                && Origin.X + ChunkSize - 1 >= localBounds.Left
                && Origin.Y <= localBounds.Top
                && Origin.Y + ChunkSize - 1 >= localBounds.Bottom;
        }

        [Access(typeof(SharedGasTileOverlaySystem), Other = AccessPermissions.ReadExecute)]
        public static void CollectVisibleChunks(
            Dictionary<Vector2i, GasOverlayChunk> chunks,
            Box2i localBounds,
            GasOverlayChunkFlags requiredFlag,
            List<GasOverlayChunk> results)
        {
            if (chunks.Count == 0 || localBounds.Left > localBounds.Right || localBounds.Bottom > localBounds.Top)
                return;

            var minChunk = GetGasChunkIndices(new Vector2i(localBounds.Left, localBounds.Bottom));
            var maxChunk = GetGasChunkIndices(new Vector2i(localBounds.Right, localBounds.Top));

            var width = (long)maxChunk.X - minChunk.X + 1;
            var height = (long)maxChunk.Y - minChunk.Y + 1;

            if (width > 0 && height > 0 && width * height <= chunks.Count)
            {
                for (var cx = minChunk.X; cx <= maxChunk.X; cx++)
                {
                    for (var cy = minChunk.Y; cy <= maxChunk.Y; cy++)
                    {
                        if (!chunks.TryGetValue(new Vector2i(cx, cy), out var chunk))
                            continue;

                        if ((chunk.GetRenderFlags() & requiredFlag) != 0)
                            results.Add(chunk);
                    }
                }

                return;
            }

            foreach (var chunk in chunks.Values)
            {
                if ((chunk.GetRenderFlags() & requiredFlag) == 0)
                    continue;

                if (chunk.Intersects(localBounds))
                    results.Add(chunk);
            }
        }

        /// <summary>
        /// Resolve a data index into <see cref="TileData"/> for the given grid index.
        /// </summary>
        public int GetDataIndex(Vector2i gridIndices)
        {
            DebugTools.Assert(InBounds(gridIndices));
            return (gridIndices.X - Origin.X) + (gridIndices.Y - Origin.Y) * ChunkSize;
        }

        private bool InBounds(Vector2i gridIndices)
        {
            return gridIndices.X >= Origin.X &&
                gridIndices.Y >= Origin.Y &&
                gridIndices.X < Origin.X + ChunkSize &&
                gridIndices.Y < Origin.Y + ChunkSize;
        }
    }

    public struct GasChunkEnumerator
    {
        private readonly GasOverlayData[] _tileData;
        private int _index = -1;

        public int X = ChunkSize - 1;
        public int Y = -1;

        public GasChunkEnumerator(GasOverlayChunk chunk)
        {
            _tileData = chunk.TileData;
        }

        public bool MoveNext(out GasOverlayData gas)
        {
            while (++_index < _tileData.Length)
            {
                X += 1;
                if (X >= ChunkSize)
                {
                    X = 0;
                    Y += 1;
                }

                gas = _tileData[_index];
                if (gas.Opacity != null || gas.FireState != 0 || gas.ByteGasTemperature.Value != 0)
                    return true;
            }

            gas = default;
            return false;
        }
    }
}
