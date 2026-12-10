"""Instancia única del agente: un solo proceso dueño de los canales.

Cerebro.py abre el chat HTTP (8080) y manda expresiones por UDP (39540) y
blendshapes por VMC (39539). Si se lanza un segundo Cerebro.py — o una demo
de VRM/ mientras el agente corre — los canales quedan "dobles": dos emisores
pisándose, dos procesos peleando por el 8080 y escrituras cruzadas sobre los
JSON de estado.

La solución es un lockfile con PID en la carpeta de datos (agente.pid):

- adquirir_instancia()  -> True si este proceso es el dueño (o si pudo pisar
                           el PID muerto que dejó un corte anterior).
- liberar_instancia()   -> borra el lock si sigue siendo nuestro.
- agente_activo()       -> PID vivo del agente, o None si no hay nadie.
- negar_si_agente_activo(contexto) -> helper para las demos de VRM/: imprime
                           el motivo y devuelve True cuando hay que abortar.

Demo: python -m Sistema.Instancia_Unica   (muestra el estado del lock)
"""

import os
import platform
from Sistema.Rutas import ruta_dato

ARCHIVO_LOCK = "agente.pid"

def _ruta_lock() -> str:
    return ruta_dato(ARCHIVO_LOCK)

def _proceso_vivo(pid: int) -> bool:
    """¿El PID sigue vivo? psutil si está; si no, ctypes (Windows) o kill(0)."""
    if pid <= 0:
        return False
    try:
        import psutil
        return bool(psutil.pid_exists(pid))
    except ImportError:
        pass
    except Exception:
        return True 

    if platform.system() == "Windows":
        try:
            import ctypes
            manejo = ctypes.windll.kernel32.OpenProcess(0x1000, False, pid)
            if manejo:
                ctypes.windll.kernel32.CloseHandle(manejo)
                return True
            return False
        except Exception:
            return False

    try:
        os.kill(pid, 0)
        return True
    except PermissionError:
        return True
    except OSError:
        return False


def agente_activo() -> int | None:
    """Devuelve el PID del agente vivo, o None si no hay nadie activo."""
    try:
        with open(_ruta_lock(), encoding="ascii") as f:
            pid = int(f.read().strip() or 0)
    except (OSError, ValueError):
        return None
    return pid if _proceso_vivo(pid) else None


def adquirir_instancia() -> bool:
    """True si este proceso pasó a ser (o ya era) el dueño del agente."""
    ruta = _ruta_lock()
    activo = agente_activo()
    if activo is not None and activo != os.getpid():
        return False
    try:
        with open(ruta, "w", encoding="ascii") as f:
            f.write(str(os.getpid()))
    except OSError as e:
        # Sin lock no hay exclusividad, pero tampoco hay que bloquear el agente:
        # se avisa y se sigue (el doble más probable — Unity + consola — igual
        # lo cubre el aviso de 8080 en Servidor_Chat).
        print(f"[AVISO] No pude escribir {ruta} ({e}): sigo sin lock.")
    return True


def liberar_instancia() -> None:
    """Borra el lock si sigue siendo de este proceso."""
    ruta = _ruta_lock()
    try:
        with open(ruta, encoding="ascii") as f:
            contenido = f.read().strip()
    except OSError:
        return
    if contenido == str(os.getpid()):
        try:
            os.remove(ruta)
        except OSError:
            pass


def negar_si_agente_activo(contexto: str) -> bool:
    """True si hay que abortar: el agente ya está corriendo y esto duplicaría."""
    pid = agente_activo()
    if pid is None:
        return False
    print(
        f"[AVISO] Ya hay un agente activo (PID {pid}): {contexto} duplicaría\n"
        "        sus canales (UDP 39540 / VMC 39539 / HTTP 8080) y verías\n"
        "        mensajes repetidos o una cara que pelea. Cerrá el agente\n"
        "        primero (escribí 'salir' en su consola) y volvé a probar."
    )
    return True


if __name__ == "__main__":
    print("Archivo de lock:", _ruta_lock())
    pid = agente_activo()
    print("Agente activo:", f"PID {pid}" if pid else "no (nadie tiene la instancia)")
    if adquirir_instancia():
        print(f"Este proceso (PID {os.getpid()}) adquirió la instancia.")
        liberar_instancia()
        print("Instancia liberada.")
    else:
        print("No se pudo adquirir: ya hay otro dueño vivo.")
