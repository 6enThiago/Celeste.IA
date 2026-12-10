# Celeste.IA

**Agente de IA personal para Windows** que monitorea tu equipo (CPU, RAM, temperatura, disco y GPU), conversa con **Gemini** y genera alertas de forma proactiva — con un **avatar 3D en Unity** que habla y cambia de expresión según el estado del sistema.

> Esta es una **selección curada para portafolio**: incluye la arquitectura completa documentada y una muestra representativa de código. Los módulos centrales (pipeline de prompts, function calling, memoria persistente y el puente con Unity) se describen pero no se publican.

## Qué hace

- **Monitorea** CPU, RAM, temperatura, disco y GPU en tiempo real.
- **Conversa** por CLI o por chat HTTP, usando Gemini a través del SDK de OpenAI.
- **Alerta de forma proactiva** cuando detecta sobrecarga, sin que se lo pidan.
- **Anime un avatar** en Unity: habla (audio) y expresa alegría / tristeza / diversión según el estado del sistema.
- **Personalidad dinámica**: el tono y la longitud de las respuestas se ajustan a la carga del sistema (relajado → saturado) para ahorrar tokens.

## Arquitectura

```
                        ┌────────────────────────────────┐
   CLI (Cerebro.py) ───►│                              │
   Chat HTTP :8080 ───►│        Cerebro.py            │──► Gemini (SDK OpenAI)
   (Unity ChatUnity)    │  pipeline + function calling │
                        └──────────────┬───────────────┘
                                       │
              ┌────────────────────────┼─────────────────────────┐
              ▼                        ▼                         ▼
      Monitoreo/*                Sistema/*                   VRM/*
   CPU·RAM·temp·disco·GPU   rutas·cifrado·instancia      puente Unity
   (alertas proactivas)     ·personalidad·herramientas        │
                                                              ├─ UDP  39540 → audio + expresiones
                                                              ├─ VMC  39539 → blendshapes (cara)
                                                              └─ HTTP 8080  → chat Unity→Cerebro
                                                                    │
                                                                    ▼
                                                           Unity (avatar VRM)
                                                           ReceptorPython.cs
                                                           ControladorCeleste.cs
                                                           ChatUnity.cs
```

Flujo de una respuesta:

1. Llega un mensaje (CLI o chat HTTP de Unity).
2. `Cerebro.py` arma el prompt (rol + personalidad según la carga del sistema) y llama a Gemini.
3. El modelo puede invocar **herramientas** (*function calling*): monitoreo, archivos, etc.
4. La respuesta se sintetiza a voz (`pyttsx3`) y se manda a Unity por **UDP**.
5. En paralelo, cada segundo se envía una **expresión** (estado del sistema) por UDP y los **blendshapes** por VMC.
6. Unity reproduce el audio, anima el parámetro `EstaHablando` y suaviza la cara.

## Estructura

```
Celeste.IA/
├── Cerebro.py                  # entry point: CLI + orquestador (pipeline, prompts, tools)
├── ControladorCeleste.cs       # Unity: arranca el backend, reproduce audio, anima la cara
├── ReceptorPython.cs           # Unity: recibe UDP 39540 (audio + expresiones)
├── ChatUnity.cs                # Unity: envía el chat por HTTP a :8080
│
├── Ia_Core/                    # núcleo de IA
│   ├── Estado_Memoria.py       #   memoria persistente de estado
│   ├── Modo_Operario.py        #   modos de operación / límites de carga
│   ├── Eventos.py              #   pipeline de eventos
│   └── Utilidades.py           #   utilidades comunes (logs JSONL, etc.)
│
├── Monitoreo/                  # sensores del sistema
│   ├── Monitor_Procesos.py     #   top de procesos por CPU/RAM      ✅ incluido
│   ├── Monitor_Disco.py        #   espacio en disco + limpieza de temporales
│   ├── Monitor_Gpu.py          #   GPU (nvidia-ml-py)
│   └── Gestor_Consultas.py     #   orquesta las lecturas y dispara alertas
│
├── Sistema/                    # infraestructura
│   ├── Rutas.py                #   rutas estables (dev vs .exe)     ✅ incluido
│   ├── Instancia_Unica.py      #   lock de instancia única          ✅ incluido
│   ├── Herramientas.py         #   esquemas + despacho de tools (function calling)
│   ├── Personalidad.py         #   tono dinámico según carga del sistema
│   ├── Cifrado.py              #   cifrado DPAPI de la API key
│   ├── Credenciales.py         #   almacén de claves (claves.dat)
│   ├── Configurar.py           #   asistente interactivo de configuración
│   ├── Organizador_Archivos.py #   mover/editar/borrar con papelera interna
│   └── Lector_Archivos.py      #   lectura de archivos de ofimática
│
├── VRM/                        # puente con Unity
│   ├── Puente_Unity.py         #   envío UDP (hablar / expresión) + bucle de expresiones
│   ├── Avatar_Cecilia.py       #   blendshapes VMC/OSC
│   ├── Servidor_Chat.py        #   servidor HTTP :8080
│   ├── Protocolo_Vmc.py        #   mensajes VMC/OSC
│   ├── Guarda_Canales.py       #   evita dobles instancias en las demos
│   └── Prueba_conexionUnity.py #   prueba aislada del socket UDP
│
└── recomendador-automatizaciones/   # skill de recomendaciones
```

✅ = archivo incluido **completo** en este repo. El resto está documentado arriba pero no se publica.

## Protocolo con Unity

**UDP `127.0.0.1:39540`** — mensajes JSON:

```json
{ "tipo": "hablar",    "archivo_audio": "C:\\...\\audio.wav" }
{ "tipo": "expresion", "estado": "overloaded", "modo": "saturado", "cpu_pct": 92.5 }
```

**VMC/OSC `127.0.0.1:39539`** — *blendshapes* de cara (API **VRM 0.x** de UniVRM).

**HTTP `POST 127.0.0.1:8080`** — chat Unity → Cerebro (`text/plain`).

## Código incluido

| Archivo | Qué muestra |
|---|---|
| `ControladorCeleste.cs` | Lanzamiento seguro del backend, reproducción de audio con control de animación, suavizado de blendshapes |
| `ReceptorPython.cs` | Hilo UDP + cola concurrente, parsing de JSON, carga de audio con `UnityWebRequest` |
| `ChatUnity.cs` | Cliente HTTP con *timeout* realista y manejo de reintentos |
| `Sistema/Rutas.py` | Resolución de rutas estable entre desarrollo y `.exe` (PyInstaller) |
| `Sistema/Instancia_Unica.py` | Lock con PID para garantizar una sola instancia (evita los «dobles») |
| `Monitoreo/Monitor_Procesos.py` | Top de procesos por CPU/RAM con `psutil` y caché |

## Correr

```bash
python Cerebro.py                              # agente por CLI
python -m VRM.Servidor_Chat                    # servidor de chat :8080
python -m Sistema.Instancia_Unica              # demo: estado del lock
python Monitoreo/Monitor_Procesos.py           # demo: procesos
```

Requisitos: **Python 3.12+**, `openai`, `psutil`, `pywin32` (obligatorios); `wmi`, `nvidia-ml-py`, `python-osc`, `pyttsx3` (opcionales). La API key de Gemini va **cifrada con DPAPI** (`claves.dat`), nunca en texto plano.

## Stack

Python · OpenAI SDK (Gemini) · psutil / WMI / nvidia-ml-py · python-osc · pyttsx3 · Unity (C#) · UniVRM (VRM 0.x)
