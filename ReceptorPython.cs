using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

public class ReceptorPython : MonoBehaviour
{
    [Header("Referencias")]
    public ControladorCeleste celeste;

    [Header("Red")]
    [Tooltip("Puerto UDP local; tiene que coincidir con el que usa VRM/Puente_Unity.py (39540).")]
    public int puerto = 39540;
    [Tooltip("Si esta activo solo escucha en 127.0.0.1: nadie de la red puede mandarle mensajes al avatar.")]
    public bool soloLocal = true;
    [Tooltip("Maximo de mensajes procesados por cuadro para no congelar Unity si la cola se acumula.")]
    public int maxMensajesPorCuadro = 8;

    private UdpClient cliente;
    private Thread hiloEscucha;
    private readonly ConcurrentQueue<string> colaMensajes = new ConcurrentQueue<string>();
    private volatile bool escuchando = true;

    void Start()
    {
        if (celeste == null)
        {
            Debug.LogError("ReceptorPython: falta asignar el campo 'celeste' en el Inspector.");
            enabled = false;
            return;
        }

        try
        {
            IPEndPoint destino = soloLocal
                ? new IPEndPoint(IPAddress.Loopback, puerto)
                : new IPEndPoint(IPAddress.Any, puerto);
            cliente = new UdpClient(destino);
        }
        catch (SocketException e)
        {
            Debug.LogError(
                $"ReceptorPython: no se pudo abrir el puerto {puerto} ({e.SocketErrorCode}). " +
                "¿Habra otra instancia de Unity o del backend usando ese puerto?"
            );
            enabled = false;
            return;
        }

        hiloEscucha = new Thread(EscucharMensajes) { IsBackground = true };
        hiloEscucha.Start();
        Debug.Log($"ReceptorPython escuchando en {(soloLocal ? "127.0.0.1" : "0.0.0.0")}:{puerto}.");
    }

    private void EscucharMensajes()
    {
        IPEndPoint origen = new IPEndPoint(IPAddress.Any, 0);
        while (escuchando)
        {
            try
            {
                byte[] datos = cliente.Receive(ref origen);
                colaMensajes.Enqueue(Encoding.UTF8.GetString(datos));
            }
            catch (SocketException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"ReceptorPython: el hilo de escucha se detuvo: {e.Message}");
                break;
            }
        }
    }

    void Update()
    {
        int tope = Mathf.Max(1, maxMensajesPorCuadro);
        int procesados = 0;
        while (procesados < tope && colaMensajes.TryDequeue(out string mensaje))
        {
            ProcesarMensaje(mensaje);
            procesados++;
        }
    }

    private void ProcesarMensaje(string json)
    {
        try
        {
            EnvoltorioTipo envoltorio = JsonUtility.FromJson<EnvoltorioTipo>(json);

            if (envoltorio == null || string.IsNullOrEmpty(envoltorio.tipo))
            {
                Debug.LogWarning($"ReceptorPython: mensaje sin tipo o JSON invalido: {json}");
                return;
            }

            if (envoltorio.tipo == "hablar")
            {
                MensajeHablar msg = JsonUtility.FromJson<MensajeHablar>(json);
                if (msg == null || string.IsNullOrEmpty(msg.archivo_audio))
                {
                    Debug.LogWarning($"ReceptorPython: mensaje 'hablar' sin archivo_audio: {json}");
                    return;
                }
                // Fix 2: log de paridad con "expresion" — antes solo se veia el fallo.
                Debug.Log($"ReceptorPython recibio hablar -> archivo_audio: '{msg.archivo_audio}'");
                StartCoroutine(CargarYReproducir(msg.archivo_audio));
            }
            else if (envoltorio.tipo == "expresion")
            {
                MensajeExpresion msg = JsonUtility.FromJson<MensajeExpresion>(json);
                if (msg == null)
                {
                    Debug.LogWarning($"ReceptorPython: mensaje 'expresion' invalido: {json}");
                    return;
                }
                Debug.Log($"ReceptorPython recibio expresion -> estado: '{msg.estado}', modo: '{msg.modo}', cpu: {msg.cpu_pct}");
                celeste.ActualizarExpresion(msg.estado, msg.modo, msg.cpu_pct);
            }
            else
            {
                Debug.LogWarning($"ReceptorPython: tipo de mensaje desconocido: '{envoltorio.tipo}'");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"ReceptorPython: no se pudo procesar el mensaje ({json}): {e.Message}");
        }
    }

    private IEnumerator CargarYReproducir(string rutaArchivo)
    {
        // Fix 1: System.Uri escapa espacios y caracteres especiales en la ruta
        // (ej. "C:\Users\Juan Perez\..."). La concatenacion manual anterior no.
        string url;
        try
        {
            url = new Uri(rutaArchivo).AbsoluteUri;
        }
        catch (UriFormatException e)
        {
            Debug.LogWarning($"ReceptorPython: ruta de audio invalida '{rutaArchivo}': {e.Message}");
            yield break;
        }

        using (UnityWebRequest peticion = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV))
        {
            peticion.timeout = 10;
            yield return peticion.SendWebRequest();

            if (peticion.result == UnityWebRequest.Result.Success)
            {
                AudioClip clip = DownloadHandlerAudioClip.GetContent(peticion);
                if (celeste != null)
                    celeste.ReproducirMensaje(clip);
            }
            else
            {
                Debug.LogWarning($"ReceptorPython: no se pudo cargar el audio '{rutaArchivo}': {peticion.error}");
            }
        }
    }

    void OnDestroy()
    {
        escuchando = false;
        cliente?.Close();
        hiloEscucha?.Join(500);
    }
}

[Serializable]
public class EnvoltorioTipo
{
    public string tipo;
}

[Serializable]
public class MensajeHablar
{
    public string tipo;
    public string archivo_audio;
}

[Serializable]
public class MensajeExpresion
{
    public string tipo;
    public string estado;
    public string modo;
    public float cpu_pct;
}
