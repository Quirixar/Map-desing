using JetBrains.Annotations;
using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Rendering;

public class FullPatrolEnemy : MonoBehaviour
{
    private enum State
    {
        Patrol, Wait, Chase, Return, Idle, Attack, Death
    }
    private State currentState = State.Patrol;

    [Header("Ruta")]
    public Transform[] wayPoints;
    private int currentIndex = 0;

    [Header("Movimientos")]
    public float moveSpeed = 2f;
    public float chaseSpeed = 2f;
    public float returnSpeed = 2f;
    public float arrivalRadius = 0.15f;
    public float stopChaseDistance = 0.6f;

    [Header("Espera")]
    public float waitTime = 4f;
    private float waitTimer = 0f;

    [Header("Detección")]
    public float detectionRadius = 4.0f;
    public float loseRadius = 5f;
    public LayerMask playerLayer;

    [Header("Daño")]
    public int damageAmount = 1;

    [Header("Componentes internos")]
    private Vector2 originPosition;
    private Transform playerTarget;
    private Rigidbody2D rb2d;
    private SpriteRenderer sr;
    private Vector2 lastMoveDir = Vector2.down;
    private Animator animator;


    [Header("Vida del jefe y furia")]
    public int maxHealth = 100;
    public int currentHealth = 100;
    public int rageThreshold = 30;
    private bool isRaging = false;
    private bool hasTriggeredZoneShake = false;
    private int damageAccumulatedForRing = 0;

    [Header("Aura")]
    public GameObject rageAuraObject;

    [Header("Ataque ligero")]
    public int meleeDamage = 2;
    public float meleeRange = 1.2f;
    public float meleeCooldown = 1.5f;

    [Header("Ataques fuertes")]
    public GameObject energyBallPrefab;
    public Transform firePoint;
    public int energyBallDamage = 5;
    public float energyBallSpeed = 5f;
    public float energyBallAoeRadius = 2f;
    public float rangedCooldown = 6f;

    public GameObject ringOrbPrefab;
    public int ringOrbCount = 6;
    public int ringOrbDamage = 4;
    public float ringOrbSpeed = 5f;
    public float ringDelayAfterDamage = 1.5f;
    private float attackTimer = 0f;
    private bool isAttacking = false;

    [Header("Muerte y recompensa")]
    public GameObject explotionVFXPrefab;
    public GameObject portalGemPrefab;
    public float deathExplotionDelay = 1.2f;

    /*[Header("Audio")]
    public AudioSource audioSource;
    public AudioClip meleeSound;
    public AudioClip energyBallLaunchSound;
    public AudioClip ringLaunchSound;
    public AudioClip rageSound;
    public AudioClip deathExplotionSound;
    */

    [Header("Camera")]
    public CameraShake cameraShake;
    public float shakeDuration = 0.5f;
    public float shakeMagnitude = 0.25f;

    [Header("Detección de paredes")]
    public float detectionDistance = 0.5f;
    public LayerMask wallLayer;


    void Start()
    {
        rb2d = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originPosition = transform.position;
        animator = GetComponent<Animator>();
        //   if (AudioSource == null) audioSource = GetComponent<AudioSource>();
        currentHealth = maxHealth;
        if (rageAuraObject != null) rageAuraObject.SetActive(false);
    }
    
    void FixedUpdate()
    {
        if (currentState == State.Death) return;
        if (attackTimer > 0f) attackTimer -= Time.fixedDeltaTime;

        CheckForPlayer();
        switch (currentState)
        {
            case State.Patrol: TickPatrol(); break;
            case State.Idle: TickIdle(); break;
            case State.Wait: TickWait(); break;
            case State.Chase: TickChase(); break;
            case State.Return: TickReturn(); break;
            case State.Attack: rb2d.linearVelocity = Vector2.zero; break;
        }
        UpdateAnimations();

    }

    private void CheckForPlayer()
    {

        if (currentState == State.Chase || currentState == State.Attack) return;
        Collider2D hit = Physics2D.OverlapCircle(transform.position, detectionRadius, playerLayer);
        if (hit != null)
        {
            playerTarget = hit.transform;
            currentState = State.Chase;
            if (!hasTriggeredZoneShake)
            {
                hasTriggeredZoneShake = true;
                if (cameraShake != null) cameraShake.Shake(shakeDuration, shakeMagnitude);
            }
        }
    }

    private void TickIdle()
    {
        rb2d.linearVelocity = Vector2.zero;
    }

    private void TickPatrol()
    {
        if (wayPoints == null || wayPoints.Length == 0)
        {
            currentState = State.Idle; return;
        }
        MoveTowards(wayPoints[currentIndex].position, moveSpeed);
        float dist = Vector2.Distance(transform.position, wayPoints[currentIndex].position);
        if (dist < arrivalRadius)
        {
            currentIndex = (currentIndex + 1) % wayPoints.Length;
            rb2d.linearVelocity = Vector2.zero;
            waitTimer = waitTime;
            currentState = State.Wait;
        }
    }

    private void TickWait()
    {
        rb2d.linearVelocity = Vector2.zero;
        waitTimer -= Time.fixedDeltaTime;
        if (waitTimer <= 0f) currentState = State.Patrol;
    }

    private void TickChase()
    {
        if (playerTarget == null)
        {
            currentState = State.Return; return;
        }
        float dist = Vector2.Distance(transform.position, playerTarget.position);
        if (dist > loseRadius)
        {
            playerTarget = null;
            hasTriggeredZoneShake = false;
            currentState = State.Return; return;
        }
        if (!isAttacking && attackTimer <= 0f)
        {
            FaceTarget(playerTarget.position);
            if (dist  <= meleeRange)
            {
                StartCoroutine(PerformMeleeAttack()); return;
            }
            else
            {
                StartCoroutine(PerformEnergyBallAttack()); return;
            }
        }
        if (dist <= stopChaseDistance)
        {
            rb2d.linearVelocity = Vector2.zero;
            FaceTarget(playerTarget.position);
            return;
        }
        MoveTowards(playerTarget.position, GetCurrentSpeed(chaseSpeed));

    }

    private void TickReturn()
    {
        float dist = Vector2.Distance(transform.position, originPosition);
        if (dist < 0.1f)
        {
            rb2d.linearVelocity = Vector2.zero;
            currentState = State.Patrol; return;
        }
        MoveTowards(originPosition, GetCurrentSpeed(returnSpeed));
    }

    private void MoveTowards(Vector2 target, float speed)
    {
        Vector2 dir = (target - (Vector2)transform.position).normalized;
        rb2d.linearVelocity = dir * speed;
        FaceTarget(target);
    }

    private void FaceTarget(Vector2 target)
    {
        Vector2 dir = (target -(Vector2)transform.position).normalized;
        if (dir.sqrMagnitude > 0.01f)
        {
            lastMoveDir = dir;
        }
    }

    public void TakeDamage(int amount)
    {
        if (currentState == State.Death) return;
        currentHealth -= amount;
        damageAccumulatedForRing += amount;
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            StartCoroutine(PerformDeath()); return;
        }
        if (animator != null) animator.SetTrigger("Hurt");
        if (!isRaging && currentHealth <= rageThreshold)
        {
            ActivateRageMode();
        }
        while (damageAccumulatedForRing >= 10)
        {
            damageAccumulatedForRing -= 10;
            StartCoroutine(PerformRingAttackAfterDelay());
        }
    }

    private float GetCurrentSpeed(float baseSpeed)
    {
        return isRaging ? baseSpeed * 1.1f : baseSpeed;
    }

    private int GetCurrentDamage(int baseDamage)
    {
        return isRaging ? Mathf.CeilToInt(baseDamage * 1.1f ) : baseDamage;
    }

    private void ActivateRageMode()
    {
        isRaging = true;
        //PlaySound(rageSound);
        if (rageAuraObject != null)
        {
            rageAuraObject.SetActive(true);
        }
    }

    private IEnumerator PerformMeleeAttack()
    {
        isAttacking = true;
        currentState = State.Attack;
        rb2d.linearVelocity = Vector2.zero;
        if (animator != null) animator.SetTrigger("Attack");
        //PlaySound(meleeSound);
        yield return new WaitForSeconds(0.25f);
        ApplyMeleeDamage();
        yield return new WaitForSeconds(0.35f);
        attackTimer = meleeCooldown;
        isAttacking = false;
        if (currentState != State.Death) currentState = State.Chase;
    }

    public void SpawnEnergyBall()
    {
        if (energyBallPrefab == null || playerTarget == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector3 dir = ((Vector2)playerTarget.position - (Vector2)spawnPos).normalized;

        GameObject proj = Instantiate(energyBallPrefab, spawnPos, Quaternion.identity);
        BossProjectile bp = proj.GetComponent<BossProjectile>();
        if (bp != null)
        {
            bp.Initialize(dir, energyBallSpeed, GetCurrentDamage(energyBallDamage), true, energyBallAoeRadius);
        }
        //PlaySound(energyBallLaunchSound);
    }

    private IEnumerator PerformRingAttackAfterDelay()
    {
        yield return new WaitForSeconds(ringDelayAfterDamage);
        if (currentState == State.Death) yield break;

        if (animator != null) animator.SetTrigger("Attack");
        //PlaySound(ringLaunchSound);
        if (ringOrbPrefab == null) yield break;

        float angleStep = 360f / ringOrbCount;
        for (int i = 0; i < ringOrbCount; i++)
        {
            float angle = i * angleStep * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            GameObject orb = Instantiate(ringOrbPrefab, transform.position, Quaternion.identity);
            BossProjectile bp = orb.GetComponent<BossProjectile>();
            if (bp != null)
            {
                bp.Initialize(dir, ringOrbSpeed, GetCurrentDamage(ringOrbDamage), false, 0f);
            }
        }
    }

    private IEnumerator PerformDeath()
    {
        currentState = State.Death;
        rb2d.linearVelocity = Vector2.zero;
        GetComponent<Collider2D>().enabled = false;

        if (rageAuraObject != null) rageAuraObject.SetActive(false);
        if (animator != null) animator.SetTrigger("Death");

        yield return new WaitForSeconds(deathExplotionDelay);

        //PlaySound(deathExplotionSound);
        if (explotionVFXPrefab != null)
        {
            Instantiate(explotionVFXPrefab, transform.position, Quaternion.identity);
        }
        if (portalGemPrefab != null)
        {
            Instantiate(portalGemPrefab, transform.position, Quaternion.identity);
        }
        Destroy(gameObject, 0.2f);
    }

    private void UpdateAnimations()
    {
        if (animator == null) return;

        bool isMoving = rb2d.linearVelocity.sqrMagnitude > 0.01f;
        animator.SetBool("isMoving", isMoving);

        Vector2 animatorDir = isMoving ? rb2d.linearVelocity.normalized : lastMoveDir;
        animator.SetFloat("MoveX", animatorDir.x);
        animator.SetFloat("MoveY", animatorDir.y);
    }

    /*private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }*/

    public void ApplyMeleeDamage()
    {
        if (playerTarget == null || currentState == State.Death) return;
        float dist = Vector2.Distance(transform.position, playerTarget.position);
        if (dist <= meleeRange + 0.3f)
        {
            var health = playerTarget.GetComponent<HealthSystem>();
            if (health != null) health.TakeDamage(GetCurrentDamage(meleeDamage));
        }
    }

    private IEnumerator PerformEnergyBallAttack()
    {
        isAttacking = true;
        currentState = State.Attack;
        rb2d.linearVelocity = Vector2.zero;
        if (animator != null) animator.SetTrigger("Attack");
        yield return new WaitForSeconds(0.3f);
        SpawnEnergyBall();
        yield return new WaitForSeconds(0.3f);
        attackTimer = rangedCooldown;
        isAttacking = false;
        if (currentState != State.Death) currentState = State.Chase;
    }

    private void OnCollisionEnter2D(Collision2D other)
    {
        if (currentState == State.Death) return;
        if (!other.gameObject.CompareTag("Player")) return;
        var dmg = other.gameObject.GetComponent<HealthSystem>();

        if (dmg != null) dmg.TakeDamage(GetCurrentDamage(damageAmount));
    }

    bool IsWallNear()
    {
        RaycastHit2D hit = Physics2D.Raycast(transform.position, lastMoveDir, detectionDistance, wallLayer);
        Debug.DrawRay(transform.position, lastMoveDir * detectionDistance, hit.collider != null ? Color.green : Color.red);
        return hit.collider != null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, loseRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, meleeRange);
    }
}
