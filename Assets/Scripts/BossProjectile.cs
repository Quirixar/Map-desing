using UnityEngine;

public class BossProjectile : MonoBehaviour
{
    private Vector2 direction;
    private float speed;
    private int damage;
    private bool isAoe;
    private float aoeRadius;
    private bool isLaunched = false; // controla si el proyectil ya saliodisparado

    [Header("Audio y Efectos")]
    public AudioClip destroySound;
    public GameObject impactVFX;
    public float lifeTime = 5f;
    public LayerMask playerLayer;


    // Si speed > 0 sale disparado de inmediato (ataque 2: Bola de energía).
    // Si speed == 0 espera a que se llame Launch() (ataque 3: esferas girando).
    public void Initialize(Vector2 dir, float spd, int dmg, bool aoe, float radius)
    {
        direction = dir.normalized;
        speed = spd;
        damage = dmg;
        isAoe = aoe;
        aoeRadius = radius;

        if (speed > 0f)
        {
            isLaunched = true;
            Destroy(gameObject, lifeTime);
        }
    }

    // dispara la esfera en una direccion especifica al terminar de girar alrededor del jefe
    public void Launch(Vector2 dir, float spd)
    {
        direction = dir.normalized;
        speed = spd;
        isLaunched = true;
        Destroy(gameObject, lifeTime);
    }

    void Update()
    {
        if (isLaunched)
        {
            transform.Translate(direction * speed * Time.deltaTime, Space.World);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.isTrigger && !other.CompareTag("Player")) return;

        // ignora al propio jefe y otros proyectiles
        if (other.CompareTag("Enemy") || other.GetComponent<BossProjectile>() != null) return;

        if (isAoe)
        {
            // ataque 2Da;o en area peque;a al impactar contra cualquier hitbox
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, aoeRadius, playerLayer);
            foreach (var hit in hits)
            {
                var health = hit.GetComponent<HealthSystem>();
                if (health != null) health.TakeDamage(damage);
            }
        }
        else if (other.CompareTag("Player"))
        {
            // ataque 3 Daño directo al jugador
            var health = other.GetComponent<HealthSystem>();
            if (health != null) health.TakeDamage(damage);
        }

        ExplodeAndDestroy();
    }

    private void ExplodeAndDestroy()
    {
        if (destroySound != null) AudioSource.PlayClipAtPoint(destroySound, transform.position);
        if (impactVFX != null) Instantiate(impactVFX, transform.position, Quaternion.identity);
        Destroy(gameObject);
    }
}