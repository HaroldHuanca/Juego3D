
using UnityEngine;

public class ControlLucesIntermitentes : MonoBehaviour
{
    [Header("Objetos Light")]
    public Light[] luces;

    [Header("Tiempo encendida (segundos)")]
    [Min(0.05f)]
    public float minimoEncendida = 0.2f;

    [Min(0.05f)]
    public float maximoEncendida = 4f;

    [Header("Tiempo apagada (segundos)")]
    [Min(0.05f)]
    public float minimoApagada = 0.1f;

    [Min(0.05f)]
    public float maximoApagada = 1f;

    private float[] temporizadores;
    private bool[] estados;
    private bool parpadeoActivo;

    private void Awake()
    {
        ApagarTodas();
    }

    private void Update()
    {
        if (!parpadeoActivo || luces == null)
            return;

        for (int i = 0; i < luces.Length; i++)
        {
            if (luces[i] == null)
                continue;

            temporizadores[i] -= Time.deltaTime;

            if (temporizadores[i] <= 0f)
            {
                // Cambiar el estado de esta luz.
                estados[i] = !estados[i];

                luces[i].enabled = estados[i];

                // Elegir cuánto durará el nuevo estado.
                if (estados[i])
                {
                    temporizadores[i] = Random.Range(
                        minimoEncendida,
                        Mathf.Max(minimoEncendida, maximoEncendida)
                    );
                }
                else
                {
                    temporizadores[i] = Random.Range(
                        minimoApagada,
                        Mathf.Max(minimoApagada, maximoApagada)
                    );
                }
            }
        }
    }

    private void ApagarTodas()
    {
        if (luces == null)
            return;

        foreach (Light luz in luces)
        {
            if (luz != null)
                luz.enabled = false;
        }
    }

    public bool ContieneLuz(Light luz) => luces != null && System.Array.Exists(luces, asignada => asignada == luz);

    public void IniciarParpadeo()
    {
        if (luces == null || luces.Length == 0)
        {
            Debug.LogWarning("No hay luces asignadas para el parpadeo.", this);
            return;
        }

        enabled = true;

        temporizadores = new float[luces.Length];
        estados = new bool[luces.Length];

        int lucesActivas = 0;
        for (int i = 0; i < luces.Length; i++)
        {
            if (luces[i] == null)
                continue;

            // Todas comienzan encendidas.
            estados[i] = true;
            luces[i].enabled = true;
            if (luces[i].isActiveAndEnabled)
                lucesActivas++;

            // Cada luz recibe su propio tiempo aleatorio.
            temporizadores[i] = Random.Range(
                minimoEncendida,
                Mathf.Max(minimoEncendida, maximoEncendida)
            );
        }

        parpadeoActivo = true;

        if (lucesActivas == 0)
            Debug.LogWarning("El parpadeo se inició sin luces activas en la jerarquía.", this);
        else
            Debug.Log($"Parpadeo iniciado con {lucesActivas} de {luces.Length} focos activos.", this);
    }

    public void DetenerParpadeo()
    {
        parpadeoActivo = false;

        ApagarTodas();

        Debug.Log("Parpadeo detenido.");
    }

    public void ApagarLuces()
    {
        DetenerParpadeo();
    }
}
