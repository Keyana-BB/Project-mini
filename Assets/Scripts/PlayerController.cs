using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PlayerController : MonoBehaviour
{
    [Header("Flight Movement")]
    public float maxSpeed = 6f;
    public float acceleration = 20f;
    public float deceleration = 15f;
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
    public float hitStopDuration = 0.1f;
    public float screenShakeDuration = 0.25f;
    public float screenShakeStrength = 0.15f;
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
    public GameObject collectibleEffect;
    public AudioClip collectibleSound;
    public AudioSource collectibleAudioSource;

    // ==== Runtime ==== //
    bool facingRight = false;
    private float currentBobbingSpeed;
    private float currentBobbingHeightMultiplier;
    private float bobbingSinePhase;
    private InputAction moveAction;
    private Vector2 moveVelocity;
    private float lastBobOffset;
    bool isDead = false;
    bool isInvincible = false;
    bool isMoving = false;
    bool wasMoving = false;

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
        currentBobbingHeightMultiplier = idleBobbingHeightMultiplier;
        currentBobbingSpeed = idleBobbingSpeed;
        lastBobOffset = GetFlightBobOffset();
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
        if (isDead) return;

        Vector2 input = moveAction.ReadValue<Vector2>();
        Vector2 targetVelocity = input.normalized * maxSpeed;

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
        StartCoroutine(HitStop());
        StartCoroutine(ScreenShake());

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

    private IEnumerator HitStop()
    {
        float previousTimeScale = Time.timeScale;

        Time.timeScale = 0f;

        yield return new WaitForSecondsRealtime(hitStopDuration);

        Time.timeScale = previousTimeScale;
    }

    private IEnumerator ScreenShake()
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
            Die();
        }
        else
        {
            isDead = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Collectible"))
        {
            if (collectibleEffect != null)
            {
                GameObject instantiatedCollectibleEffect = Instantiate(collectibleEffect);
                collectibleEffect.transform.position = transform.position;
            }
            if (collectibleSound != null)
            {
                StartCoroutine(PlaySound(collectibleSoundStartTime, collectibleSoundEndTime, collectibleSound, collectibleAudioSource));
            }
            Destroy(collision.gameObject);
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
