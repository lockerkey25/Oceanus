using System;
using System.Collections.Generic;
using UnityEngine;

// One picture in a gallery page (the < and > on a page, e.g. the different predators or corals).
[Serializable]
public class CatalogItem
{
    public string name;
    [Tooltip("Small line under the name, e.g. the Latin name.")]
    public string subtitle;
    [TextArea(2, 6)] public string text;
    public Sprite icon;
    [Tooltip("Used when there is no icon: a PNG saved as a .bytes file in a Resources folder, e.g. Catalog/coral_staghorn.")]
    public string pictureFile;
    [Tooltip("Empty = always shown. \"ending:0\" / \"ending:1\" = once that story ending has been reached. \"coral:staghorn\" = once that coral has been read with F in the Reef. (??? before.)")]
    public string unlock;
    [Tooltip("Set on a real photograph: who took it and its licence, shown under the words (the CC licences require it).")]
    public string credit;
    [NonSerialized] public CatalogEntry from;     // set on a drawing made from a page, so it keeps that page's tint
}

// One page of the Catalog. A page with a Gallery is flipped through with < and >. A page whose Parent is set is not
// listed on its own: it becomes one picture in its parent's gallery (Microplastics is a picture of Ocean Trash).
[Serializable]
public class CatalogEntry
{
    [Tooltip("Unique name used in code and for saving, e.g. \"seaweed\". Don't rename it after release.")]
    public string id;
    public string title;
    [Tooltip("Small label under the title, e.g. Plant, Pollution, Predator.")]
    public string category;
    [Tooltip("Picture shown on the page. Optional.")]
    public Sprite icon;
    [Tooltip("One short sentence.")]
    [TextArea(1, 3)] public string shortText;
    [Tooltip("The \"learn more\" explanation: 2 to 4 sentences.")]
    [TextArea(3, 8)] public string longText;
    [Tooltip("The id of the page this one is a picture of (empty = a page of its own in the list).")]
    public string parent;
    [Tooltip("Pictures to flip through with < and > (predators, corals, endings). Empty = a normal page.")]
    public List<CatalogItem> gallery = new List<CatalogItem>();
    [Tooltip("Real photographs of the thing, flipped to after the game's own drawing. pictureFile + credit.")]
    public List<CatalogItem> photos = new List<CatalogItem>();
    [Tooltip("Where the underlined \"Learn more\" goes: a reputable source that is not Wikipedia. Empty = the built-in link for this id.")]
    public string url;
    [Tooltip("Set on a form the main character took (fish, gannet, turtle): the pop-up then says ACHIEVEMENT and these words " +
             "instead of ADDED TO CATALOG.")]
    public string achievement;
}

// All Catalog pages, as an asset the whole team can edit in the Inspector (text, icons, order).
// Created at Assets/Resources/CatalogDatabase.asset by "Oceanus > Scene Setup (already done) > Set Up Catalog + Endless Mode".
// If that asset is missing, the built-in defaults below are used (text only, no icons).
[CreateAssetMenu(fileName = "CatalogDatabase", menuName = "Oceanus/Catalog Database")]
public class CatalogDatabase : ScriptableObject
{
    public List<CatalogEntry> entries = new List<CatalogEntry>();

    public static List<CatalogEntry> Defaults()
    {
        return new List<CatalogEntry>
        {
            new CatalogEntry
            {
                id = "seaweed", title = "Seaweed", category = "Plant / Food",
                shortText = "Seaweed restores your HP.",
                longText = "Seaweed and other algae are the base of many ocean food chains. They make their own food from sunlight, " +
                           "and give small animals a place to feed and hide. Healthy seaweed beds also soak up carbon dioxide from the water.",
            },
            new CatalogEntry
            {
                id = "trash", title = "Ocean Trash", category = "Pollution",
                shortText = "Trash hurts you. Swim around it.",
                longText = "Millions of tons of plastic and other waste reach the ocean every year. Animals can mistake it for food or " +
                           "get tangled in it, and plastic can last for hundreds of years before it breaks down.",
            },
            new CatalogEntry
            {
                id = "microplastics", title = "Microplastics", category = "Pollution",
                shortText = "Tiny bits of plastic that hurt you too.",
                longText = "Microplastics are plastic pieces smaller than 5 millimetres. They form when larger plastic breaks apart in " +
                           "sunlight and waves. Small animals swallow them, and they can move up the food chain to larger fish.",
            },
            new CatalogEntry
            {
                id = "predator", title = "Predators", category = "Animal",
                shortText = "Bigger fish will eat you. Hide in the coral.",
                longText = "Large predators such as tuna, sharks and groupers keep the reef in balance by hunting weak or sick fish. " +
                           "Smaller fish survive by staying alert and hiding in the coral.",
            },
            new CatalogEntry
            {
                id = "coral", title = "Coral Reef", category = "Habitat",
                shortText = "Coral is a safe place to hide.",
                longText = "Coral reefs cover less than 1% of the ocean floor, yet are home to about a quarter of all marine species. " +
                           "Their branches shelter small fish. Heat stress makes corals bleach white, and bleached coral can die.",
            },
        };
    }
}
