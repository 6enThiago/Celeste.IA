using System.Collections;
using System.IO;
using UnityEngine;
using VRM;

public class ControladorCeleste : MonoBehaviour
{
    [Header("Componentes de Celeste")]
    public Animator animator;
    public AudioSource audioSource;
    public VRMBlendShapeProxy blendShapeProxy;

    [Header("Backend de Python (opcional)")]
    [Tooltip("Arranca el backend junto con Unity. Si el comando no existe, solo avisa en la consola.")]
    public bool iniciarBackend = true;
    [Tooltip("Ejecutable o comando del backend. 'python' esta en el PATH; mas adelante puede ser el .exe de PyInstaller.")]
    public string rutaBackend = "python";
    [Tooltip("Argumentos del comando. El entry point del repo es Cerebro.py.")]
    public string argumentosBackend = "Cerebro.py";
    [Tooltip("Carpeta desde la que se ejecuta el backend (la raiz del repo). Vacia = se hereda la de Unity.")]
    public string carpetaTrabajoBackend = "C:\\Users\\Usuario\\Desktop\\Celeste.IA";

    private static readonly int ParametroHablando = Animator.StringToHash("EstaHablando");

    // Claves VRM 0.x cacheadas: crearlas en cada mensaje (Python manda una
    // expresion por segundo) generaria basura para el GC sin motivo.
    private static readonly BlendShapeKey ClaveAlegria = BlendShapeKey.CreateFromPreset(BlendShapePreset.Joy);
    private static readonly BlendShapeKey ClaveTristeza = BlendShapeKey.CreateFromPreset(BlendShapePreset.Sorrow);
    private static readonly BlendShapeKey ClaveDiversion = BlendShapeKey.CreateFromPreset(BlendShapePreset.Fun);

    // Valores objetivo (los fija ActualizarExpresion) y valores actuales que
    // Update() acerca de a poco: la cara no salta de golpe.
    private float objetivoAlegria, objetivoTristeza, objetivoDiversion;
    private float alegriaActual, tristezaActual, diversionActual;

    private const float VelocidadSuavizado = 5f;    // unidades por segundo
    private const float UmbralCambio = 0.0005f;

    private Coroutine corutinaAudio;
    private System.Diagnostics.Process backendProcess;

    void Start()
    {
        // Solo completa lo que no este asignado en el Inspector: pisar lo que
        // el usuario eligio en el editor es un bug tipico de este patron.
        if (animator == null) animator = GetComponent<Animator>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (blendShapeProxy == null) blendShapeProxy = GetComponent<VRMBlendShapeProxy>();

        if (blendShapeProxy == null)
        {
            Debug.LogWarning(
                "No se encontro VRMBlendShapeProxy en este GameObject. " +
                "Las expresiones faciales no van a funcionar hasta que este " +
                "componente este presente (UniVRM lo agrega solo al importar el .vrm)."
            );
        }

        if (iniciarBackend)
            ArrancarBackend();
    }

    private void ArrancarBackend()
    {
        if (string.IsNullOrEmpty(rutaBackend))
        {
            Debug.LogWarning("ControladorCeleste: no hay ruta de backend configurada; se omite el arranque.");
            return;
        }

        if (!ExisteEjecutable(rutaBackend))
        {
            Debug.LogWarning(
                $"ControladorCeleste: no se encontro '{rutaBackend}'. Revisa la ruta o el PATH, o " +
                "desactiva 'iniciar Backend'. El backend tambien se puede lanzar a mano con " +
                "'python Cerebro.py' desde la raiz del repo."
            );
            return;
        }

        try
        {
            var inicio = new System.Diagnostics.ProcessStartInfo
            {
                FileName = rutaBackend,
                Arguments = string.IsNullOrEmpty(argumentosBackend) ? "" : argumentosBackend,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            if (!string.IsNullOrEmpty(carpetaTrabajoBackend))
                inicio.WorkingDirectory = carpetaTrabajoBackend;

            backendProcess = new System.Diagnostics.Process { StartInfo = inicio };
            backendProcess.ErrorDataReceived += (s, e) => { if (e.Data != null) Debug.LogWarning($"[Cerebro.py:ERR] {e.Data}"); };
            backendProcess.Start();
            backendProcess.BeginOutputReadLine();
            backendProcess.BeginErrorReadLine();

            Debug.Log($"ControladorCeleste: backend iniciado ({rutaBackend} {argumentosBackend}).");
        }
        catch (System.Exception e)
        {
            Debug.LogError("ControladorCeleste: no se pudo iniciar el backend: " + e.Message);
        }
    }

    // Busca el comando en una ruta directa (File.Exists) o en el PATH del
    // sistema (p. ej. "python", que no tiene carpeta propia).
    private static bool ExisteEjecutable(string ruta)
    {
        if (string.IsNullOrEmpty(ruta)) return false;
        if (File.Exists(ruta)) return true;
        if (ruta.IndexOfAny(new char[] { '/', '\\' }) >= 0) return false;

        string nombre = ruta.EndsWith(".exe", System.StringComparison.OrdinalIgnoreCase) ? ruta : ruta + ".exe";
        string path = System.Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (string carpeta in path.Split(Path.PathSeparator))
        {
            string limpia = carpeta.Trim();
            if (limpia.Length > 0 && File.Exists(Path.Combine(limpia, nombre)))
                return true;
        }
        return false;
    }

    // Llamado por ReceptorPython cuando llega un mensaje "hablar" de Python.
    public void ReproducirMensaje(AudioClip clipDeAudio)
    {
        if (audioSource == null || clipDeAudio == null)
        {
            Debug.LogWarning("ReproducirMensaje: falta audioSource o clipDeAudio.");
            return;
        }

        audioSource.clip = clipDeAudio;
        audioSource.Play();

        if (animator != null)
            animator.SetBool(ParametroHablando, true);

        // En vez de StopAllCoroutines() (que mataria cualquier otra corutina
        // futura de este componente) se controla solo la del audio.
        if (corutinaAudio != null)
            StopCoroutine(corutinaAudio);
        corutinaAudio = StartCoroutine(EsperarFinDelAudio());
    }

    private IEnumerator EsperarFinDelAudio()
    {
        while (audioSource != null && audioSource.isPlaying)
            yield return null;

        if (animator != null)
            animator.SetBool(ParametroHablando, false);

        corutinaAudio = null;
    }

    // Llamado por ReceptorPython cuando llega un mensaje "expresion" de Python.
    // Solo fija los valores objetivo; el suavizado lo hace Update().
    public void ActualizarExpresion(string estado, string modo, float cpuPct)
    {
        Debug.Log($"[ControladorCeleste] ActualizarExpresion -> estado: '{estado}', modo: '{modo}', cpu: {cpuPct}");

        float joy = 0f, sorrow = 0f, fun = 0f;

        if (estado == "overloaded")
            sorrow = 0.8f;
        else if (modo == "saturado")
            sorrow = 0.4f;
        else if (modo == "concentracion")
            joy = 0.8f; //temporal para notar el cambio
        else if (modo == "enfoque" || modo == "auto")
            fun = 0.15f;
        else
            Debug.LogWarning($"ActualizarExpresion: valor de 'modo' no reconocido: '{modo}'");

        objetivoAlegria = joy;
        objetivoTristeza = sorrow;
        objetivoDiversion = fun;
        // cpuPct queda disponible por si se quiere afinar mas la expresion
        // (p. ej. sudor cuando la CPU pasa del 90%).
    }

    void Update()
    {
        if (blendShapeProxy == null) return;

        float nuevaAlegria = Mathf.MoveTowards(alegriaActual, objetivoAlegria, VelocidadSuavizado * Time.deltaTime);
        float nuevaTristeza = Mathf.MoveTowards(tristezaActual, objetivoTristeza, VelocidadSuavizado * Time.deltaTime);
        float nuevaDiversion = Mathf.MoveTowards(diversionActual, objetivoDiversion, VelocidadSuavizado * Time.deltaTime);

        bool cambio =
            !Mathf.Approximately(nuevaAlegria, alegriaActual) ||
            !Mathf.Approximately(nuevaTristeza, tristezaActual) ||
            !Mathf.Approximately(nuevaDiversion, diversionActual);

        alegriaActual = nuevaAlegria;
        tristezaActual = nuevaTristeza;
        diversionActual = nuevaDiversion;

        // Apply() recorre todos los blend shapes: solo se llama cuando algo
        // cambio de verdad (entre un mensaje y el siguiente no hay nada que
        // repintar).
        if (!cambio) return;

        blendShapeProxy.ImmediatelySetValue(ClaveAlegria, alegriaActual);
        blendShapeProxy.ImmediatelySetValue(ClaveTristeza, tristezaActual);
        blendShapeProxy.ImmediatelySetValue(ClaveDiversion, diversionActual);
        blendShapeProxy.Apply();
    }

    void OnApplicationQuit()
    {
        DetenerBackend();
    }

    void OnDestroy()
    {
        DetenerBackend();
    }

    private void DetenerBackend()
    {
        if (backendProcess == null) return;

        try
        {
            if (!backendProcess.HasExited)
                backendProcess.Kill();
        }
        catch (System.Exception)
        {
            // El proceso ya habia salido solo: nada que hacer.
        }
        finally
        {
            backendProcess.Close();
            backendProcess = null;
        }
    }
}
