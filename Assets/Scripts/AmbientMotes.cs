using UnityEngine;

/// <summary>
/// Particules d'ambiance qui flottent sur la carte (comme sur les concepts V2) :
/// - labyrinthe : poussière bleu-vert côté bleu, braises orangées côté rouge ;
/// - forêt : lucioles jaune-vert.
/// Petits halos additifs qui dérivent lentement et scintillent ; aucune collision, aucun effet sur le jeu.
/// </summary>
public class AmbientMotes : MonoBehaviour
{
    struct Mote
    {
        public SpriteRenderer sr;
        public Vector2 pos, vel;
        public float phase, size, alpha;
        public Color color;
    }

    Mote[] motes;
    Vector2 half;
    bool embers;

    public void Init(MapKind kind, Vector2 worldSize, int count, System.Random rng)
    {
        half = worldSize * 0.5f;
        embers = kind == MapKind.Maze;
        motes = new Mote[count];
        for (int i = 0; i < count; i++)
        {
            var p = new Vector2(((float)rng.NextDouble() - 0.5f) * worldSize.x, ((float)rng.NextDouble() - 0.5f) * worldSize.y);
            Color c;
            if (kind == MapKind.Maze)
                c = p.x < 0f ? new Color(0.45f, 0.85f, 0.8f) : new Color(1f, 0.55f, 0.2f);
            else
                c = (i % 3 == 0) ? new Color(1f, 0.8f, 0.35f) : new Color(0.75f, 1f, 0.45f);
            float size = Mathf.Lerp(0.16f, 0.32f, (float)rng.NextDouble());
            var m = new Mote
            {
                pos = p,
                vel = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.25f,
                phase = (float)rng.NextDouble() * 50f,
                size = size,
                alpha = Mathf.Lerp(0.35f, 0.75f, (float)rng.NextDouble()),
                color = c,
            };
            m.sr = Shapes.GlowSprite(transform, "Mote", c, 24, p, size);
            motes[i] = m;
        }
    }

    void Update()
    {
        if (motes == null) return;
        float dt = Time.deltaTime, t = Time.time;
        for (int i = 0; i < motes.Length; i++)
        {
            ref var m = ref motes[i];
            // dérive en boucle douce ; les braises montent un peu
            var wander = new Vector2(Mathf.PerlinNoise(t * 0.25f, m.phase) - 0.5f, Mathf.PerlinNoise(m.phase, t * 0.25f) - 0.5f) * 0.9f;
            if (embers && m.color.r > 0.9f) wander.y += 0.18f;
            m.pos += (m.vel + wander) * dt;
            if (m.pos.x < -half.x) m.pos.x += half.x * 2f; else if (m.pos.x > half.x) m.pos.x -= half.x * 2f;
            if (m.pos.y < -half.y) m.pos.y += half.y * 2f; else if (m.pos.y > half.y) m.pos.y -= half.y * 2f;
            // scintillement : s'allume et s'éteint lentement, avec un léger crépitement
            float blink = Mathf.Clamp01(Mathf.Sin(t * 0.9f + m.phase) * 0.7f + 0.45f) * (0.8f + 0.2f * Mathf.Sin(t * 9f + m.phase * 3f));
            var c = m.color;
            c.a = m.alpha * blink;
            m.sr.color = c;
            m.sr.transform.localPosition = m.pos;
            m.sr.transform.localScale = Vector3.one * m.size * (0.8f + 0.25f * blink);
        }
    }
}
