using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

public class PlayerController : MonoBehaviour
{
    public EyeController eyeController;

    [Header("Flight Movement")]
    public float maxSpeed = 6f;
    public float acceleration = 20f;
    public float deceleration = 15f;
    public float touchingWallMaxSpeed = 2f;
    public float wallHitStopDuration = 0.1f;
    public float wallScreenShakeDuration = 0.25f;
    public float wallScreenShakeStrength = 0.15f;
    public float flyingSoundStartTime = 0.3f;
    public float flyingSoundEndTime = 0.6f;
    public float flyingSoundLoopDelay = 0.2f;
    public AudioClip flyingSound;
    public AudioSource flyingAudioSource;

    [Header("Rotation Settings")]
    public float rotationSpeed = 10f;
    public float maxTiltAngle = 35f;
    public float baseTiltAngle = 35f;
    public float upDiagonalTiltAngle = 25f;
    public float upVerticalTiltAngle = 65f;
    public float downDiagonalTiltAngle = 72.5f;
    public float downVerticalTiltAngle = 72.5f;

    [Header("Flight Bobbing")]
    public float minFlightBobbingHeight = 0.1f;
    public float maxFlightBobbingHeight = 0.4f;
    public float idleBobbingSpeed = 2f;
    public float movingBobbingSpeed = 3f;
    public float bobbingSpeedLerpTime = 5f;
    public float idleBobbingHeightMultiplier = 1f;
    public float movingBobbingHeightMultiplier = 2f; 
    public float bobbingHeightLerpTime = 5f;      // how fast the bobbing eases to the target

    [Header("Death Settings")]
    public float deathHitStopDuration = 0.1f;
    public float deathScreenShakeDuration = 0.25f;
    public float deathScreenShakeStrength = 0.15f;
    public float respawnDelay = 2f;
    public float deathGravityScale = 2f;
    public float deathSoundStartTime = 0f;
    public float deathSoundEndTime = 0.3f;
    public GameObject deathEffect;
    public AudioClip deathSound;
    public AudioSource deathAudioSource;

    [Header("Collectible Settings")]
    public float collectibleSoundStartTime = 0f;
    public float collectibleSoundEndTime = 1f;
    public int amountToCollect = 7;
    public GameObject collectibleEffect;
    public AudioClip collectibleSound;
    public AudioSource collectibleAudioSource;

    [Header("Ending")]
    public Image endingImage;
    public TMP_Text ending1TmpText;
    public TMP_Text ending2TmpText;
    public TMP_Text ending3TmpText;
    public TMP_Text credits;
    public float endingFadeDuration = 3f;
    public float endingRespawnTime = 5f;
    public AudioSource endingAudioSource;
    public AudioClip endingSound;

    // ==== Runtime ==== //
    bool facingRight = false;
    private float currentBobbingSpeed;
    private float currentBobbingHeightMultiplier;
    private float bobbingSinePhase;
    private InputAction moveAction;
    private Vector2 moveVelocity;
    private float lastBobOffset;
    bool isDead = false;
    bool endingStarted = false;
    bool isInvincible = false;
    bool isMoving = false;
    bool wasMoving = false;
    bool isTouchingWall = false;
    int currentAmountToCollect;
    List<string> collectedItems = new List<string>();
    enum Ending
    {
        None,
        Flower,
        Other,
        Secret
    }
    Ending currentEnding = Ending.None;

    // ==== Component References ==== //
    private Rigidbody2D rb;
    Animator animator;
    SpriteRenderer sr;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;

        // WASD built in code, no Input Actions asset needed
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
    }

    private void OnEnable() => moveAction.Enable();
    private void OnDisable() => moveAction.Disable();

    private void Start()
    {
        currentAmountToCollect = amountToCollect;
        currentBobbingHeightMultiplier = idleBobbingHeightMultiplier;
        currentBobbingSpeed = idleBobbingSpeed;
        lastBobOffset = GetFlightBobOffset();

        SetAlpha(endingImage, 0f);
        SetAlpha(ending1TmpText, 0f);
        SetAlpha(ending2TmpText, 0f);
        SetAlpha(ending3TmpText, 0f);
    }

    private void Update()
    {
        if (deathEffect != null)
        {
            deathEffect.SetActive(isDead);
        }

        UpdateAnimations();
    }

    private void FixedUpdate()
    {
        if (isDead || endingStarted) return;

        rb.angularVelocity = 0f;

        Vector2 input = moveAction.ReadValue<Vector2>();
        float desiredSpeed = isTouchingWall ? touchingWallMaxSpeed : maxSpeed;
        Vector2 targetVelocity = input.normalized * desiredSpeed;

        RotatePlayer(input.normalized);

        // Accelerate when there's input, decelerate when there isn't
        float rate = input.sqrMagnitude > 0.01f ? acceleration : deceleration;
        moveVelocity = Vector2.MoveTowards(moveVelocity, targetVelocity, rate * Time.fixedDeltaTime);
        isMoving = moveVelocity.sqrMagnitude > 0.01f;

        if (isMoving && !flyingAudioSource.isPlaying)
        {
            StartCoroutine(LoopFlyingSound());
        }
        else if (!isMoving && flyingAudioSource.isPlaying)
        {
            flyingAudioSource.Stop();
        }

        wasMoving = isMoving;

        // Determine Bobbing Speed and Ease its transition
        float targetBobbingSpeed = isMoving ? movingBobbingSpeed : idleBobbingSpeed;
        currentBobbingSpeed = Mathf.Lerp(currentBobbingSpeed, targetBobbingSpeed, bobbingSpeedLerpTime * Time.fixedDeltaTime);

        // Ease the multiplier toward its target so changes don't cause a hop
        float targetBobbingHeight = isMoving ? movingBobbingHeightMultiplier : idleBobbingHeightMultiplier;
        currentBobbingHeightMultiplier = Mathf.Lerp(currentBobbingHeightMultiplier, targetBobbingHeight, bobbingHeightLerpTime * Time.fixedDeltaTime);

        // Bobbing: velocity needed to follow the bob offset this physics step
        bobbingSinePhase += currentBobbingSpeed * Time.fixedDeltaTime;
        float bobOffset = GetFlightBobOffset();
        float bobVelocityY = (bobOffset - lastBobOffset) / Time.fixedDeltaTime;
        lastBobOffset = bobOffset;

        rb.linearVelocity = moveVelocity + Vector2.up * bobVelocityY;
    }

    // Offset oscillates between min and max bobbing height, scaled by the multiplier
    private float GetFlightBobOffset()
    {
        float blend = (Mathf.Sin(bobbingSinePhase) + 1f) * 0.5f; // 0..1
        return Mathf.Lerp(minFlightBobbingHeight, maxFlightBobbingHeight, blend) * currentBobbingHeightMultiplier;
    }

    private void RotatePlayer(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.01f)
            return;

        // Only update facing direction when horizontal input exists.
        if (direction.x > 0.01f)
        {
            facingRight = true;
        }
        else if (direction.x < -0.01f)
        {
            facingRight = false;
        }

        sr.flipX = facingRight;

        float horizontalTiltAngle = facingRight ? -baseTiltAngle : baseTiltAngle;
        float targetAngle;

        if (direction.y > 0.01f) // Moving up
        {
            if (Mathf.Abs(direction.x) > 0.01f)
            {
                targetAngle = direction.x > 0f ? upDiagonalTiltAngle : -upDiagonalTiltAngle;
            }
            else
            {
                targetAngle = facingRight ? upVerticalTiltAngle : -upVerticalTiltAngle;
            }
        }
        else if (direction.y < -0.01f) // Moving down
        {
            if (Mathf.Abs(direction.x) > 0.01f)
            {
                targetAngle = direction.x > 0f ? -downDiagonalTiltAngle : downDiagonalTiltAngle;
            }
            else
            {
                targetAngle = facingRight ? -downVerticalTiltAngle : downVerticalTiltAngle;
            }
        }
        else
        {
            targetAngle = facingRight ? -baseTiltAngle : baseTiltAngle;
        }

        float newAngle = Mathf.MoveTowardsAngle(rb.rotation, targetAngle, rotationSpeed * Time.fixedDeltaTime);

        rb.MoveRotation(newAngle);
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        isMoving = false;

        // Death feedback.
        StartCoroutine(HitStop(deathHitStopDuration));
        StartCoroutine(ScreenShake(deathScreenShakeDuration, deathScreenShakeStrength));

        currentBobbingSpeed = 0f;
        currentBobbingHeightMultiplier = 0f;
        moveVelocity = Vector2.zero;
        rb.gravityScale = deathGravityScale;

        if (deathSound != null)
        {
            StartCoroutine(PlaySound(deathSoundStartTime, deathSoundEndTime, deathSound, deathAudioSource));
        }

        Invoke("Respawn", respawnDelay);
    }

    private IEnumerator PlaySound(float startTime, float endTime, AudioClip clip, AudioSource audioSource)
    {
        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.time = startTime;
        audioSource.Play();

        while (audioSource.isPlaying && audioSource.time < endTime)
        {
            yield return null;
        }

        audioSource.Stop();
    }

    private IEnumerator LoopFlyingSound()
    {
        while (isMoving)
        {
            yield return StartCoroutine(PlaySound(flyingSoundStartTime, flyingSoundEndTime, flyingSound, flyingAudioSource));

            yield return new WaitForSeconds(flyingSoundLoopDelay);
        }
    }

    private void Respawn()
    {
        SceneManager.LoadScene(0);
    }

    private void UpdateAnimations()
    {
        if (isMoving)
        {
            animator.SetBool("IsMoving", true);
        }
        else if (!isMoving && !isDead)
        {
            animator.SetBool("IsMoving", false);
        }
        else
        {
            animator.speed = 0f;
        }
    }

    private void CheckEndingProgress()
    {
        // Secret sequence
        string[] secretSequence =
        {
        "Other",
        "Flower",
        "Other",
        "Flower",
        "Other",
        "Flower",
        "Other"
    };

        // Check whether the collected sequence matches the secret sequence
        bool secretMatch = true;

        for (int i = 0; i < collectedItems.Count; i++)
        {
            if (collectedItems[i] != secretSequence[i])
            {
                secretMatch = false;
                break;
            }
        }

        if (secretMatch && collectedItems.Count == 7)
        {
            currentEnding = Ending.Secret;
            return;
        }

        // Don't overwrite an already established normal ending
        if (currentEnding != Ending.None)
            return;

        int flowers = 0;
        int others = 0;

        foreach (string item in collectedItems)
        {
            if (item == "Flower")
                flowers++;
            else if (item == "Other")
                others++;
        }

        if (flowers >= 3)
            currentEnding = Ending.Flower;

        else if (others >= 4)
            currentEnding = Ending.Other;
    }

    private void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private void DisplayEnding()
    {
        TMP_Text selectedEnding = null;

        switch (currentEnding)
        {
            case Ending.Flower:
                selectedEnding = ending1TmpText;
                break;

            case Ending.Other:
                selectedEnding = ending2TmpText;
                break;

            case Ending.Secret:
                selectedEnding = ending3TmpText;
                break;
        }

        if (selectedEnding != null)
        {
            StartCoroutine(FadeInEnding(selectedEnding));
        }
    }

    private IEnumerator FadeInEnding(TMP_Text selectedEnding)
    {
        float elapsedTime = 0f;

        while (elapsedTime < endingFadeDuration)
        {
            elapsedTime += Time.deltaTime;

            float alpha = Mathf.Lerp(0f, 1f, elapsedTime / endingFadeDuration);

            SetAlpha(endingImage, alpha * (240f / 255f));
            SetAlpha(selectedEnding, alpha);
            SetAlpha(credits, alpha);

            yield return null;
        }

        SetAlpha(endingImage, 240f / 255f);
        SetAlpha(selectedEnding, 1f);
        SetAlpha(credits, 1f);
    }

    private IEnumerator HitStop(float hitStopDuration)
    {
        float previousTimeScale = Time.timeScale;

        Time.timeScale = 0f;

        yield return new WaitForSecondsRealtime(hitStopDuration);

        Time.timeScale = previousTimeScale;
    }

    private IEnumerator ScreenShake(float screenShakeDuration, float screenShakeStrength)
    {
        Camera mainCamera = Camera.main;

        if (mainCamera == null || screenShakeDuration <= 0f)
            yield break;

        Transform cameraTransform = mainCamera.transform;
        Vector3 originalPosition = cameraTransform.localPosition;

        float elapsed = 0f;

        while (elapsed < screenShakeDuration)
        {
            float strengthMultiplier = 1f - (elapsed / screenShakeDuration);

            Vector2 randomOffset = Random.insideUnitCircle
                * screenShakeStrength
                * strengthMultiplier;

            cameraTransform.localPosition = originalPosition
                + new Vector3(randomOffset.x, randomOffset.y, 0f);

            elapsed += Time.unscaledDeltaTime;

            yield return null;
        }

        cameraTransform.localPosition = originalPosition;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Wall"))
        {
            isTouchingWall = true;
            StartCoroutine(HitStop(wallHitStopDuration));
            StartCoroutine(ScreenShake(wallScreenShakeDuration, wallScreenShakeStrength));
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Wall"))
        {
            isTouchingWall = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Collectible"))
        {
            string itemName = collision.gameObject.name.Replace("(Clone)", "").Trim();
            collectedItems.Add(itemName);
            CheckEndingProgress();

            if (collectibleEffect != null)
            {
                GameObject instantiatedCollectibleEffect = Instantiate(collectibleEffect);
                instantiatedCollectibleEffect.transform.position = transform.position;
            }
            if (collectibleSound != null)
            {
                StartCoroutine(PlaySound(collectibleSoundStartTime, collectibleSoundEndTime, collectibleSound, collectibleAudioSource));
            }
            Destroy(collision.gameObject);

            currentAmountToCollect--;

            if (collectedItems.Count >= 7)
            {
                endingStarted = true;

                eyeController.enabled = false;
                currentBobbingSpeed = 0f;
                currentBobbingHeightMultiplier = 0f;
                moveVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.linearVelocity = Vector2.zero;

                DisplayEnding();
                StartCoroutine(PlaySound(0f, endingRespawnTime, endingSound, endingAudioSource));
                Invoke("Respawn", endingRespawnTime);
            }
        }

        if (collision.gameObject.CompareTag("SafeZone"))
        {
            isInvincible = true;
        }

        if (collision.gameObject.CompareTag("EyeLight") && !isInvincible)
        {
            Die();
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("SafeZone"))
        {
            isInvincible = false;
        }
    }
}
