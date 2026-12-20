using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ChunkManager : MonoBehaviour
{
    GameObject player;
    ChunkSplitter chunkSplitter;

    [SerializeField] List<Tilemap> tilemaps;

    [Header("Chunk Settings")]
    public int chunkSize = 16;
    public Vector2Int renderDistance = new Vector2Int(2, 1);

    [Tooltip("Loaded chunks are kept until they are this many chunks outside the render distance, so moving back and forth over a border loads nothing")]
    public int unloadMargin = 1;

    readonly HashSet<Vector2Int> loadedChunks = new HashSet<Vector2Int>();
    readonly List<Vector2Int> chunksToUnload = new List<Vector2Int>();

    Vector2Int lastPlayerChunk = new Vector2Int(int.MaxValue, int.MaxValue);

    void Awake()
    {
        player = GameObject.FindWithTag("Player");
        chunkSplitter = GetComponent<ChunkSplitter>();
    }

    void Start()
    {
        chunkSplitter.InitializeChunkCache(tilemaps);
        KeepWholeColliders();
        ClearAllTilemaps();
        
        Vector2Int currentPlayerChunk = chunkSplitter.GetChunkCoord(player.transform.position);
        lastPlayerChunk = currentPlayerChunk;
        RenderVisibleChunks(currentPlayerChunk);
    }

    void Update()
    {
        Vector2Int currentPlayerChunk = chunkSplitter.GetChunkCoord(player.transform.position);

        if (currentPlayerChunk != lastPlayerChunk)
        {
            lastPlayerChunk = currentPlayerChunk;
            RenderVisibleChunks(currentPlayerChunk);
        }
    }

    // Only the drawn tiles are loaded and unloaded. The colliders keep the shape of the whole level that is saved in the scene:
    // rebuilding them at every chunk border was the lag, and this way the ground and grapple points never disappear.
    void KeepWholeColliders()
    {
        foreach (Tilemap tilemap in tilemaps)
        {
            if (tilemap == null) continue;
            CompositeCollider2D composite = tilemap.GetComponent<CompositeCollider2D>();
            TilemapCollider2D tileCollider = tilemap.GetComponent<TilemapCollider2D>();
            if (composite == null || tileCollider == null) continue;

            if (composite.pathCount == 0) composite.GenerateGeometry();
            composite.generationType = CompositeCollider2D.GenerationType.Manual;
            tileCollider.enabled = false;
        }
    }

    // Loads the chunks that came into range and unloads the ones that are well out of it
    void RenderVisibleChunks(Vector2Int centerChunk)
    {
        for (int x = -renderDistance.x; x <= renderDistance.x; x++)
        {
            for (int y = -renderDistance.y; y <= renderDistance.y; y++)
            {
                Vector2Int targetChunkCoord = new Vector2Int(centerChunk.x + x, centerChunk.y + y);
                if (loadedChunks.Add(targetChunkCoord))
                    SetChunk(targetChunkCoord, true);
            }
        }

        chunksToUnload.Clear();
        foreach (Vector2Int chunk in loadedChunks)
        {
            if (Mathf.Abs(chunk.x - centerChunk.x) > renderDistance.x + unloadMargin || Mathf.Abs(chunk.y - centerChunk.y) > renderDistance.y + unloadMargin)
                chunksToUnload.Add(chunk);
        }
        foreach (Vector2Int chunk in chunksToUnload)
        {
            loadedChunks.Remove(chunk);
            SetChunk(chunk, false);
        }
    }

    void SetChunk(Vector2Int chunk, bool load)
    {
        List<ChunkTiles> batches = chunkSplitter.GetBatchesInChunk(chunk);
        if (batches == null) return;

        foreach (ChunkTiles batch in batches)
            batch.tilemap.SetTiles(batch.positions, load ? batch.tiles : batch.empty);
    }

    void ClearAllTilemaps()
    {
        foreach (Tilemap tilemap in tilemaps)
        {
            if (tilemap != null)
            {
                tilemap.ClearAllTiles();
            }
        }
    }
}