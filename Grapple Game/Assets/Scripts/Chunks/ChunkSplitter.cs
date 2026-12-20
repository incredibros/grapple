using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ChunkSplitter : MonoBehaviour
{
    ChunkManager chunkManager;

    Dictionary<Vector2Int, List<TileData>> cachedChunks;
    // The same tiles as ready-made arrays, so a whole chunk is set with one call per tilemap
    Dictionary<Vector2Int, List<ChunkTiles>> cachedBatches;

    void Awake()
    {
        chunkManager = GetComponent<ChunkManager>();
    }

    public void InitializeChunkCache(List<Tilemap> tilemaps)
    {
        cachedChunks = new Dictionary<Vector2Int, List<TileData>>();

        foreach (Tilemap tilemap in tilemaps)
        {
            if (tilemap == null) continue;
            tilemap.CompressBounds();
            BoundsInt bounds = tilemap.cellBounds;

            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                {
                    Vector3Int internalPos = new Vector3Int(x, y, 0); 
                    TileBase tile = tilemap.GetTile(internalPos);
                    
                    if (tile == null) continue;

                    Vector3 cellCenter = tilemap.GetCellCenterWorld(internalPos);
                    Vector3 worldPos = new Vector3(cellCenter.x, cellCenter.y, 0);

                    Vector2Int chunkCoord = GetChunkCoord(worldPos);

                    TileData data = new TileData(new Vector2Int(x, y), worldPos, tile, tilemap);

                    if (!cachedChunks.ContainsKey(chunkCoord))
                    {
                        cachedChunks[chunkCoord] = new List<TileData>();
                    }
                    cachedChunks[chunkCoord].Add(data);
                }
            }
        }

        BuildBatches();
    }

    void BuildBatches()
    {
        cachedBatches = new Dictionary<Vector2Int, List<ChunkTiles>>();

        foreach (KeyValuePair<Vector2Int, List<TileData>> chunk in cachedChunks)
        {
            List<ChunkTiles> batches = new List<ChunkTiles>();
            // Tiles were added one tilemap after another, so each tilemap's tiles are next to each other in the list
            int start = 0;
            while (start < chunk.Value.Count)
            {
                Tilemap tilemap = chunk.Value[start].originTilemap;
                int end = start;
                while (end < chunk.Value.Count && chunk.Value[end].originTilemap == tilemap) end++;

                batches.Add(new ChunkTiles(tilemap, chunk.Value.GetRange(start, end - start)));
                start = end;
            }
            cachedBatches[chunk.Key] = batches;
        }
    }

    public List<ChunkTiles> GetBatchesInChunk(Vector2Int chunkCoord)
    {
        return cachedBatches.TryGetValue(chunkCoord, out List<ChunkTiles> batches) ? batches : null;
    }

    public List<TileData> GetTilesInChunk(Vector2Int chunkCoord)
    {
        if (cachedChunks.TryGetValue(chunkCoord, out List<TileData> tiles))
        {
            return tiles;
        }
        return null; 
    }

    public Dictionary<Vector2Int, List<TileData>> GetAllCachedChunks()
    {
        return cachedChunks;
    }

    public Vector2Int GetChunkCoord(Vector3 pos)
    {
        return new Vector2Int(Mathf.FloorToInt(pos.x / chunkManager.chunkSize), Mathf.FloorToInt(pos.y / chunkManager.chunkSize));
    }
}

// All tiles of one tilemap in one chunk
public class ChunkTiles
{
    public Tilemap tilemap;
    public Vector3Int[] positions;
    public TileBase[] tiles;
    public TileBase[] empty;   // same length, all null: unloads the chunk

    public ChunkTiles(Tilemap tilemap, List<TileData> data)
    {
        this.tilemap = tilemap;
        positions = new Vector3Int[data.Count];
        tiles = new TileBase[data.Count];
        empty = new TileBase[data.Count];
        for (int i = 0; i < data.Count; i++)
        {
            positions[i] = (Vector3Int)data[i].gridPos;
            tiles[i] = data[i].tile;
        }
    }
}

[Serializable]
public class TileData
{
    public Vector2Int gridPos;
    public Vector2 worldPos;
    public TileBase tile;
    public Tilemap originTilemap;

    public TileData(Vector2Int gridPos, Vector2 worldPos, TileBase tile, Tilemap originTilemap)
    {
        this.gridPos = gridPos;
        this.worldPos = worldPos;
        this.tile = tile;
        this.originTilemap = originTilemap;
    }
}