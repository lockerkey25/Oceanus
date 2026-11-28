using System;
using UnityEngine;

// The fish's health. HP slowly drains over time (hunger), food heals, trash hurts.
// Put this on the player fish. The HPBar UI listens to OnHealthChanged to update,
// and DamageFlash listens to OnDamaged to flash the fish red.
public class FishHealth : MonoBehaviour
{
    [Header("Health")]
    [Tooltip("Maximum and starting HP.")]
    public float maxHealth = 100f;

    [Tooltip("Current HP. Set at runtime; starts at maxHealth.")]
    [SerializeField] private float currentHealth;

    [Header("Decay Over Time")]
    [Tooltip("Lose HP automatically as time passes (hunger).")]
    public bool decayOverTime = true;
    [Tooltip("Eating food also refills the hunger timer, so the next hunger bite is a full interval away.")]
    public bool foodRefillsHunger = true;
    [Tooltip("Hunger only counts down while the player has control (not in cutscenes, tutorial cards or the title card). The very first bite also comes this many seconds later than usual.")]
    public float firstBiteGrace = 10f;

    [Tooltip("How much HP is lost each interval.")]
    public float decayAmount = 5f;

    [Tooltip("Seconds between each automatic HP loss.")]
    public float decayInterval = 5f;

    [Tooltip("Hunger runs this many times faster while swimming (playtest feedback: moving should make you hungrier).")]
    public float movingHungerRate = 1.35f;
    [Tooltip("...and this fast while resting (still or barely drifting).")]
    public float restingHungerRate = 0.55f;
    [Tooltip("Speed (world units / s) above which the fish counts as swimming.")]
    public float movingSpeed = 0.6f;
    private Vector2 lastPos, lastCam;
    private float smoothSpeed;
    /// <summary>True while the fish is swimming (hunger runs faster).</summary>
    public bool IsSwimming => smoothSpeed > movingSpeed;

    [Header("Death")]
    [Tooltip("Log a message when HP hits zero. Hook your own game-over here later.")]
    public bool logOnDeath = true;

    // Fired whenever HP changes, passing (current, max). The HP bar subscribes to this.
    public event Action<float, float> OnHealthChanged;

    // Fired when HP goes down, passing (amount lost, whether it came from time decay).
    public event Action<float, bool> OnDamaged;

    // Fired when HP goes up, passing the amount gained.
    public event Action<float> OnHealed;

    // Fired once when HP reaches zero.
    public event Action OnDied;

    // Fired on every change with the signed amount (+ healed, - lost) and what caused it
    // ("Food", "Trash", "Hunger", ...). HpPopups uses it for the floating numbers.
    public event Action<float, string> OnHpChangedBy;

    private float decayTimer;
    private PlayerMovement reefPlayer;
    private PlayerMovement_chase chasePlayer;
    // For stages whose player is not a PlayerMovement (the bird): decides whether hunger runs.
    [System.NonSerialized] public System.Func<bool> controlOverride;
    public bool HasControl()
    {
        if (controlOverride != null) return controlOverride();
        if (reefPlayer != null) return reefPlayer.inputEnabled;
        if (chasePlayer != null) return chasePlayer.inputEnabled;
        return true;
    }
    private bool dead;
    // Set during a cutscene: nothing can hurt it.
    [System.NonSerialized] public bool invulnerable;

    public float Current => currentHealth;
    public float Max => maxHealth;
    // 1 right after a hunger tick, falling to 0 when the next one hits. 1 if hunger is switched off.
    // The very first bite comes First Bite Grace later; the bar drains across that whole wait (it used to sit
    // full during the grace, which playtesters read as "hunger doesn't go down when you spawn").
    public float TimeToNextDecayFraction => decayOverTime && decayInterval > 0f
        ? Mathf.Clamp01(decayTimer / (firstBitePending ? decayInterval + firstBiteGrace : decayInterval)) : 1f;
    private bool firstBitePending = true;
    public bool IsDead => dead;
    public float Fraction => maxHealth > 0f ? currentHealth / maxHealth : 0f;

    void Awake()
    {
        // Set HP in Awake (not Start) so other scripts reading it in their own
        // Start, like the HP bar, always see a full bar instead of 0.
        currentHealth = maxHealth;
        decayTimer = decayInterval + firstBiteGrace;   // a gentle start: the first bite is later
        lastPos = transform.position;
        reefPlayer = GetComponent<PlayerMovement>();
        chasePlayer = GetComponent<PlayerMovement_chase>();
        if (GetComponent<HpPopups>() == null) gameObject.AddComponent<HpPopups>();   // floating +/- numbers
    }

    void Start()
    {
        // Announce the starting value so any UI shows a full bar immediately.
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    void Update()
    {
        if (dead || !decayOverTime) return;

        // How fast is the fish actually swimming? (smoothed, so a single twitch doesn't count)
        Vector2 pos = transform.position;
        float dt = Time.deltaTime;
        // In the shark chase the scrolling level carries the fish along: measure its own swimming
        // relative to the camera there, or it would always count as swimming.
        Vector2 camPos = chasePlayer != null && Camera.main != null ? (Vector2)Camera.main.transform.position : Vector2.zero;
        if (dt > 0f)
        {
            float sp = ((pos - lastPos) - (camPos - lastCam)).magnitude / dt;
            if (sp > 50f) sp = 0f;   // teleport / respawn
            smoothSpeed = Mathf.Lerp(smoothSpeed, sp, 1f - Mathf.Exp(-6f * dt));
        }
        lastPos = pos; lastCam = camPos;

        if (!HasControl()) return;   // the hunger clock waits while the player cannot act
        decayTimer -= dt * (IsSwimming ? movingHungerRate : restingHungerRate);
        if (decayTimer <= 0f)
        {
            decayTimer += decayInterval;   // += (not =) keeps timing steady across frames
            firstBitePending = false;
            ApplyDamage(decayAmount, true, "Hunger");
        }
    }

    // Restore HP (from eating food). Clamped to maxHealth.
    public void Heal(float amount) => Heal(amount, "Food");

    public void Heal(float amount, string cause)
    {
        if (dead || amount <= 0f) return;
        if (foodRefillsHunger && cause == "Food") { decayTimer = decayInterval; firstBitePending = false; }   // fed: the hunger clock starts over

        float before = currentHealth;
        SetHealth(currentHealth + amount);

        float gained = currentHealth - before;
        if (gained > 0f)
        {
            OnHealed?.Invoke(gained);
            OnHpChangedBy?.Invoke(gained, cause);
        }
    }

    // Lose HP (from trash, bites...). Clamped to zero, triggers death at zero.
    public void Damage(float amount) => Damage(amount, "Hurt");

    public void Damage(float amount, string cause)
    {
        ApplyDamage(amount, false, cause);
    }

    private void ApplyDamage(float amount, bool fromDecay, string cause)
    {
        if (dead || invulnerable || amount <= 0f) return;

        float before = currentHealth;
        SetHealth(currentHealth - amount);

        float lost = before - currentHealth;
        if (lost > 0f)
        {
            OnDamaged?.Invoke(lost, fromDecay);
            OnHpChangedBy?.Invoke(-lost, cause);
        }

        if (currentHealth <= 0f && !dead)
        {
            dead = true;
            if (logOnDeath) Debug.Log($"{name} has died (HP reached 0).");
            OnDied?.Invoke();
        }
    }

    private void SetHealth(float value)
    {
        currentHealth = Mathf.Clamp(value, 0f, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }
}
