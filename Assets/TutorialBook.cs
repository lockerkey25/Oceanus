using System;
using System.Collections.Generic;
using UnityEngine;

// Every tutorial card, from Resources/Tutorials/cards.json: the one place their words are written. The cards that
// pop up in game read their words from here, and so does OPTIONS > TUTORIALS, which shows the ones met so far.
//
// A card in the file:
//   id, title                       always
//   stage                           "chase", "reef", "bird" or "boss": its row in OPTIONS > TUTORIALS
//   seen                            the Tutorials flags; any of them means the player has met it
//   clips: [{ sheet, caption }]     a clip card (ClipCard), or instead:
//   text, keys, picture, art        a word card: its words, keycaps under them, a catalog page's picture (its id),
//                                   or "hunger" for the drawn hunger bar
public static class TutorialBook
{
    [Serializable] class Book { public Card[] cards; }

    [Serializable]
    public class Card
    {
        public string id, stage, title, text, picture, art;
        public string[] keys, seen;
        public Part[] clips;
        public bool HasClips => clips != null && clips.Length > 0;
    }

    [Serializable] public class Part { public string sheet, caption; }

    static Card[] cards;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => cards = null;

    static Card[] All
    {
        get
        {
            if (cards != null) return cards;
            TextAsset file = Resources.Load<TextAsset>("Tutorials/cards");
            Book book = file != null ? JsonUtility.FromJson<Book>(file.text) : null;
            if (book == null || book.cards == null) Debug.LogWarning("TutorialBook: Resources/Tutorials/cards.json is missing or broken.");
            return cards = book != null && book.cards != null ? book.cards : new Card[0];
        }
    }

    public static Card Get(string id) => Array.Find(All, c => c.id == id);

    // A word card's title and words. Left as they are if the file has no such card.
    public static void Words(string id, ref string title, ref string text)
    {
        Card card = Get(id);
        if (card == null) return;
        title = card.title;
        text = card.text ?? "";
    }

    // Has the player met it? (Oceanus > Test Shortcuts > Unlock Everything counts them all.)
    public static bool Met(Card card)
    {
        if (Progress.DevUnlockAll) return true;
        if (card.seen != null)
            foreach (string flag in card.seen)
                if (Tutorials.Seen(flag)) return true;
        return false;
    }

    // The ids of a stage's cards that have been met, in the file's order.
    public static string[] MetIn(string stage)
    {
        var met = new List<string>();
        foreach (Card c in All) if (c.stage == stage && Met(c)) met.Add(c.id);
        return met.ToArray();
    }

    public static int CountIn(string stage)
    {
        int n = 0;
        foreach (Card c in All) if (c.stage == stage) n++;
        return n;
    }
}
