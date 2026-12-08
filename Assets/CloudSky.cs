using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// The sky above the sea, in layers of depth: plain blue, far wisps, the back clouds, the big sunlit cumulus and a
// low bank by the horizon (Resources/Sky, split from the old single picture by Tools/cloud_layers.py).
//   Depth : the nearer the layer, the more it moves past as the camera does, and the faster the wind takes it.
//   Loop  : the old picture joins up left to right, and so does every layer: copies simply repeat, never mirrored.
//   Life  : every cloud layer billows a little (Sky/CloudDrift.shader). All unlit, so underwater lights leave the sky alone.
// The bird stage makes one itself. Scenes that still hold the old picture (the shark chase's looping strip, the
// reef's and the classic menu's tiles) get one in its place as they load, so no scene had to be edited.
[DefaultExecutionOrder(500)]   // after the cameras have moved
public class CloudSky : MonoBehaviour
{
    const string OldArt = "Free-Sky-with-Clouds";

    public float y;                    // world height of the picture's centre
    public float factor = 0.12f;       // how much of the camera's travel the middle clouds show (0 = infinitely far)
    public float scale = 1f;
    public string sortingLayer = "bg";
    public int sortingOrder = -50;     // five layers from here up

    class Layer
    {
        public string name;
        public float near, wind, billow, billowSpeed;   // near: times `factor`. wind: world units a second.
        public Sprite sprite;
        public Material material;
        public readonly List<SpriteRenderer> copies = new List<SpriteRenderer>();
    }

    Layer[] layers;
    float startX, startTime;
    bool started;

    static Layer[] Stack() => new[]
    {
        new Layer { name = "base",  near = 0f,    wind = 0f,     billow = 0f,   billowSpeed = 0f },
        new Layer { name = "far",   near = 0.35f, wind = 0.025f, billow = 0f,   billowSpeed = 0f },
        new Layer { name = "back",  near = 0.7f,  wind = 0.05f,  billow = 3f,   billowSpeed = 0.09f },
        new Layer { name = "main",  near = 1.4f,  wind = 0.09f,  billow = 4f,   billowSpeed = 0.12f },
        new Layer { name = "front", near = 2.8f,  wind = 0.17f,  billow = 3.5f, billowSpeed = 0.17f },
    };

    // null if the layers or the shader are missing (the caller keeps what it had)
    public static CloudSky Create(float y, float factor, string sortingLayer = "bg", int sortingOrder = -50)
    {
        Shader shader = Resources.Load<Shader>("Sky/CloudDrift");
        Layer[] stack = Stack();
        foreach (Layer l in stack)
        {
            Texture2D picture = Resources.Load<Texture2D>("Sky/" + l.name);
            if (picture == null || shader == null) return null;
            picture.wrapModeU = TextureWrapMode.Repeat;
            l.sprite = Sprite.Create(picture, new Rect(0f, 0f, picture.width, picture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            l.material = new Material(shader) { name = "Sky " + l.name };
            l.material.SetVector("_Size", new Vector4(picture.width, picture.height, 0f, 0f));
            l.material.SetFloat("_Billow", l.billow);
            l.material.SetFloat("_Speed", l.billowSpeed);
        }
        CloudSky sky = new GameObject("Sky").AddComponent<CloudSky>();
        sky.layers = stack;
        sky.y = y;
        sky.factor = factor;
        sky.sortingLayer = sortingLayer;
        sky.sortingOrder = sortingOrder;
        return sky;
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null || layers == null) return;
        float camX = cam.transform.position.x;
        float halfW = cam.orthographicSize * cam.aspect;
        if (!started) { started = true; startX = camX; startTime = Time.time; }   // all layers begin lined up, as in the old picture

        for (int n = 0; n < layers.Length; n++)
        {
            Layer l = layers[n];
            float follow = Mathf.Clamp01(factor * l.near);
            float width = l.sprite.bounds.size.x * scale;
            float left = startX * follow + camX * (1f - follow) - l.wind * (Time.time - startTime) - width * 0.5f;
            if (n == 0) left = camX - width * 0.5f;                        // plain blue: it just stays with the view

            int first = Mathf.FloorToInt((camX - halfW - left) / width);
            int needed = Mathf.FloorToInt((camX + halfW - left) / width) - first + 1;
            while (l.copies.Count < needed) l.copies.Add(NewCopy(l, n));

            for (int i = 0; i < l.copies.Count; i++)
            {
                SpriteRenderer r = l.copies[i];
                bool used = i < needed;
                if (r.gameObject.activeSelf != used) r.gameObject.SetActive(used);
                if (!used) continue;
                int k = first + i;
                r.transform.position = new Vector3(left + (k + 0.5f) * width, y, 0f);
                r.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }

    SpriteRenderer NewCopy(Layer l, int order)
    {
        GameObject go = new GameObject(l.name);
        go.transform.SetParent(transform, false);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = l.sprite;
        r.sharedMaterial = l.material;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = sortingOrder + order;
        return r;
    }

    void OnDestroy()
    {
        if (layers == null) return;
        foreach (Layer l in layers) { Destroy(l.sprite); Destroy(l.material); }
    }

    // ------------------------------------------------------------------ in place of the old picture

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= Replace;     // domain reload is off
        SceneManager.sceneLoaded += Replace;
    }

    static void Replace(Scene scene, LoadSceneMode mode)
    {
        // the shark chase: one looping strip
        foreach (ParallaxLoop loop in FindObjectsByType<ParallaxLoop>())
        {
            if (loop.gameObject.scene != scene || !loop.enabled || loop.sprite == null || !loop.sprite.name.StartsWith(OldArt)) continue;
            if (Create(loop.y, loop.factor * 1.6f, loop.sortingLayer, loop.sortingOrder) != null) loop.enabled = false;
        }

        // the reef and the classic menu: pictures set side by side
        var tiles = new List<SpriteRenderer>();
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>())
            if (r.gameObject.scene == scene && r.enabled && r.sprite != null && r.sprite.name.StartsWith(OldArt)) tiles.Add(r);
        if (tiles.Count == 0) return;
        CloudSky sky = Create(tiles[0].bounds.center.y, 0.12f, tiles[0].sortingLayerName, tiles[0].sortingOrder);
        if (sky == null) return;
        sky.scale = Mathf.Abs(tiles[0].transform.lossyScale.y);
        foreach (SpriteRenderer r in tiles) r.enabled = false;
    }
}
