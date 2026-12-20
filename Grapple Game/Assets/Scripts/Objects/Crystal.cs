using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Crystal : MonoBehaviour
{
    SpriteRenderer sP;
    Player player;
    [SerializeField] float travelTime;
    Vector2 startingPos;
    bool hasCrystal;

    void Awake()
    {
        player = GameObject.FindWithTag("Player").GetComponent<Player>();
        
        sP = GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        startingPos = (Vector2) transform.position;

        // Already collected in a previous session
        if (SaveSystem.Current != null && SaveSystem.Current.IsCrystalCollected(SaveId))
            Destroy(gameObject);
    }

    // Stable ID for the save file: scene + starting position (crystals don't move in the editor between saves).
    // If you move a crystal in the editor, old saves will treat it as a new crystal
    public string SaveId => gameObject.scene.name + ":" + Mathf.RoundToInt(startingPos.x * 10) + "," + Mathf.RoundToInt(startingPos.y * 10);

    void Update()
    {
        // A crystal only counts once you land safely with it (like Celeste strawberries)
        if (hasCrystal && player.tempData.OnGround && !player.tempData.IsDead)
        {
            player.tempData.Crystals++;
            SaveSystem.Current?.MarkCrystalCollected(SaveId);
            Destroy(gameObject);
        }
    }
    
    #region Event Handler
    public void OnCrystalPickUp(GameObject player)
    {
        if (hasCrystal) return;
        sP.enabled = true;
        transform.GetChild(0).gameObject.SetActive(false);
        hasCrystal = true;
        StartCoroutine(GoToPlayer(player.transform));
    }

    IEnumerator GoToPlayer(Transform player)
    {
        float time = 0f;
        while (time < travelTime)
        {
            transform.position = Vector2.Lerp(startingPos, player.position, time / travelTime);
            time += Time.deltaTime;
            yield return null;
        }

        transform.position = startingPos;
        sP.enabled = false;
    }

    void OnRespawn()
    {
        if (hasCrystal)
        {
            hasCrystal = false;
            transform.GetChild(0).gameObject.SetActive(true);
            sP.enabled = true;
        }
    }
    #endregion

    #region Events
    void OnEnable()
    {
        player.events.OnRespawn += OnRespawn;
    }

    void OnDisable()
    {
        player.events.OnRespawn -= OnRespawn;
    }
    #endregion
}
