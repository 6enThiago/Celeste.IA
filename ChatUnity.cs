using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

public class ChatUnity : MonoBehaviour
{
    [Header("UI")]
    public TMP_InputField inputField;

    [Header("Coneccion con el Cerebro")]
    [Tooltip("Endpoint HTTP que recibe el texto. Lo levanta Cerebro.py con VRM/Servidor_Chat.py.")]
    public string urlCerebro = "http://127.0.0.1:8080";
    [Tooltip("Segundos maximos de espera. El modelo puede tardar 17-75 s y reintenta, por eso no es 10.")]
    public int timeoutSegundos = 90;
    [Tooltip("Opcional: donde se muestra la respuesta de Celeste. Si se deja vacio, solo va a la consola de Unity.")]
    public TMP_Text panelRespuesta;

    void Start()
    {
        if (inputField == null)
        {
            Debug.LogError("ChatUnity: falta asignar el campo 'inputField' en el Inspector.");
            enabled = false;
            return;
        }

        // Envia el mensaje automaticamente al presionar la tecla Enter
        inputField.onSubmit.AddListener(EnviarMensaje);
    }

    void OnDestroy()
    {
        // Sin esto el listener queda colgado si el objeto se destruye antes que el InputField.
        if (inputField != null)
            inputField.onSubmit.RemoveListener(EnviarMensaje);
    }

    public void EnviarMensaje(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return;

        StartCoroutine(PostMensaje(texto));
    }

    IEnumerator PostMensaje(string texto)
    {
        using (UnityWebRequest www = new UnityWebRequest(urlCerebro, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(texto);
            www.uploadHandler = new UploadHandlerRaw(bodyRaw);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "text/plain; charset=utf-8");
            www.timeout = timeoutSegundos;

            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                // El texto se deja en el input para poder reintentar sin perderlo.
                Debug.LogWarning(
                    $"ChatUnity: no se pudo enviar el mensaje ({www.error}, codigo {www.responseCode}). " +
                    $"Fijate que haya un servidor HTTP escuchando en {urlCerebro}."
                );
                yield break;
            }

            string respuesta = www.downloadHandler.text;
            if (!string.IsNullOrEmpty(respuesta))
            {
                Debug.Log($"ChatUnity: respuesta del Cerebro: {respuesta}");
                if (panelRespuesta != null)
                    panelRespuesta.text = respuesta;
            }
        }

        // Limpia la caja y reactiva el cursor solo cuando el envio salio bien.
        if (inputField != null)
        {
            inputField.text = "";
            inputField.ActivateInputField();
        }
    }
}
