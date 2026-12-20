using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class OverlayMenu : MonoBehaviour
{
    Player player;

    UIDocument overlayDocument;
    VisualElement overlayVE;

    Label crystalLabel;

    void Awake()
    {
        player = GameObject.FindWithTag("Player").GetComponent<Player>();

        overlayDocument = GetComponent<UIDocument>();

        FindElements();
    }

    void Start()
    {
        overlayVE.style.display = DisplayStyle.None;
    }

    int shownCrystals = -1;

    void Update()
    {
        // Only rebuild the text when the number changes (avoids making a new string every frame)
        if (player.tempData.Crystals == shownCrystals) return;
        shownCrystals = player.tempData.Crystals;
        UpdateText(shownCrystals.ToString());
    }

    void FindElements()
    {
        overlayVE = overlayDocument.rootVisualElement;
        
        crystalLabel = overlayVE.Q<Label>("Crystal");
    }

    void UpdateText(string newText)
    {
        crystalLabel.text = newText;
    }
}
