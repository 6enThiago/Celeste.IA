# Celeste.IA

**Un agente de IA que vive en tu PC, mira cómo va tu equipo y reacciona.**

Celeste no es un chatbot más. Es una compañera virtual para Windows que **lee el estado real de tu máquina** (CPU, RAM, temperatura, disco y GPU) y lo usa para **hablarte, alertarte y hasta cambiar de cara**. Si tu equipo está tranquilo, habla relajada; si se satura, se avisa sola y acorta sus respuestas para no gastar tokens. Todo con un **avatar 3D en Unity** que reproduce su voz y expresa alegría, concentración o cansancio según lo que pase en tu sistema.

> **Nota de portafolio:** este repo es una selección curada. Documenta la arquitectura completa e incluye una muestra representativa de código; los módulos centrales (pipeline de prompts, *function calling*, memoria persistente y el puente con Unity) se describen pero no se publican.

## La idea

La mayoría de los asistentes de IA no saben nada de tu equipo. Celeste sí:

- **Sabe cómo estás** → monitorea CPU, RAM, temperatura, disco y GPU en tiempo real.
- **Te avisa antes de que colapse** → alertas proactivas cuando detecta sobrecarga, sin que se lo pidas.
- **Se adapta a la situación** → ajusta el tono y la longitud de sus respuestas según la carga del sistema (relajado → equilibrado → saturado), ahorrando tokens cuando la máquina está al límite.
- **Se nota en la cara** → un avatar en Unity que habla con su voz y cambia de expresión según el estado del sistema.

## Qué compone el proyecto

Celeste se arma en **cuatro capas** que hablan entre sí:

### 1. El cerebro — `Cerebro.py`
El punto de entrada y orquestador. Recibe un mensaje (por la CLI o por el chat HTTP de Unity), arma el prompt —rol + personalidad dinámica—, llama a **Gemini** a través del SDK de OpenAI y puede invocar **herramientas** (*function calling*) para leer el sistema, consultar archivos, etc. Además decide **cuándo hablar sin que se lo pidan** (alertas proactivas) y sintetiza la respuesta a voz.

### 2. Los sentidos — `Monitoreo/`
Módulos que leen el hardware: procesos (CPU/RAM), disco, GPU y temperatura. `Gestor_Consultas.py` orquesta las lecturas y dispara las alertas. Todo vuelve al cerebro para que sepa cómo está la máquina en cada momento.

### 3. El carácter — `Sistema/` + `Ia_Core/`
- **`Sistema/Personalidad.py`** → dos ejes que no se pisan: un *nivel* que se deriva de la carga del sistema (relajado / equilibrado / saturado) y un *rol social* (asistente, amigo, sirviente, buscador). De ahí sale el tono y la longitud de cada respuesta.
- **`Ia_Core/`** → memoria persistente de estado, modos de operación y pipeline de eventos: Celeste recuerda qué pasó y mantiene coherencia entre sesiones.
- **`Sistema/Herramientas.py`** → los esquemas y el despacho de las herramientas que el modelo puede invocar.
- **`Sistema/`** aporta además la infraestructura: rutas estables (desarrollo vs `.exe`), instancia única, cifrado DPAPI de la API key y organización de archivos.

### 4. El cuerpo — `VRM/` + Unity
El puente que conecta a Celeste con su avatar:
- **`VRM/Puente_unity.py`** → manda audio y expresiones por **UDP (39540)**.
- **`VRM/Avatar_Cecilia.py`** → manda los *blendshapes* de la cara por **VMC/OSC (39539)**.
- **`VRM/Servidor_Chat.py`** → levanta el chat **HTTP (8080)** que usa la UI de Unity.

Del lado de Unity, tres scripts reciben eso: `ReceptorPython.cs` (escucha el UDP), `ControladorCeleste.cs` (arranca el backend, reproduce el audio y anima la cara) y `ChatUnity.cs` (envía tu mensaje al cerebro).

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
