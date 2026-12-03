using UnityEngine;

// Deja a la criatura de pie e inmóvil: congela su animación en una pose y le da un
// balanceo lento, como si respirara. Para un modelo que solo tiene animación de caminar.
public class CriaturaQuieta : MonoBehaviour
{
    public Animator animator;
    [Range(0f, 1f)] public float pose = 0.3f;
    [Tooltip("Grados de balanceo a cada lado.")]
    [Range(0f, 10f)] public float balanceo = 2.5f;
    [Min(0.05f)] public float velocidad = 0.45f;

    private Quaternion rotacionBase;
    private float semilla;

    void Awake()
    {
        rotacionBase = transform.localRotation;
        semilla = Random.value * 10f;
    }

    void OnEnable()
    {
        if (animator == null) return;
        animator.speed = 1f;
        animator.Play(0, 0, pose);
        animator.Update(0f);
        animator.speed = 0f;
    }

    void Update()
    {
        float t = Time.time * velocidad + semilla;
        float lado = Mathf.Sin(t) * balanceo;
        float frente = Mathf.Sin(t * 0.63f + 1.3f) * balanceo * 0.6f;
        transform.localRotation = rotacionBase * Quaternion.Euler(frente, 0f, lado);
    }
}
