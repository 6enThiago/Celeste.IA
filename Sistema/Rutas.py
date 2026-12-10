"""Rutas del agente, estables en desarrollo y en .exe.

En desarrollo todo vive en la raíz del proyecto. En un .exe empaquetado con
PyInstaller el CWD no es confiable (puede ser cualquier carpeta y, en modo
onefile, los recursos se extraen a un temp: sys._MEIPASS). Por eso acá se
resuelve contra un lugar estable:

- Recursos de solo lectura (assets, .env de respaldo) -> sys._MEIPASS si está congelado.
- Archivos escribibles (estado, audio, logs) -> %APPDATA%\\Celeste si está
  congelado (así funciona aunque el .exe viva en Program Files), o la raíz
  del proyecto en desarrollo.
"""

import os
import sys

# Raíz del proyecto en desarrollo: la carpeta contenedora de Sistema/.
_RAIZ_DEV = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def enpaquetado() -> bool:
    """True si corre dentro de un .exe congelado por PyInstaller."""
    return getattr(sys, "frozen", False)

def carpeta_recursos() -> str:
    """Carpeta de recursos de solo lectura (.env, assets)."""
    if enpaquetado():
        # En onefile es el temp de extracción; en onedir, la carpeta del .exe.
        return getattr(sys, "_MEIPASS", os.path.dirname(sys.executable))
    return _RAIZ_DEV

def carpeta_datos() -> str:
    """Carpeta escribible para estado, audio y logs."""
    if enpaquetado():
        base = os.environ.get("APPDATA") or os.path.dirname(sys.executable)
        carpeta = os.path.join(base, "Celeste")
    else:
        carpeta = _RAIZ_DEV
    os.makedirs(carpeta, exist_ok=True)
    return carpeta

def ruta_recurso(nombre: str) -> str:
    """Ruta a un recurso de solo lectura (empaquetado o del repo)."""
    return os.path.join(carpeta_recursos(), nombre)

def ruta_dato(nombre: str) -> str:
    """Ruta a un archivo escribible (estado, log, etc.)."""
    return os.path.join(carpeta_datos(), nombre)

def ruta_audio_temporal() -> str:
    """Carpeta donde se dejan los wavs que después lee Unity."""
    return os.path.join(carpeta_datos(), "audio_temporal_celeste")

def ruta_claves() -> str:
    """Almacén cifrado de secretos (claves.dat, DPAPI; ver Sistema.Cifrado)."""
    return ruta_dato("claves.dat")

if __name__ == "__main__":
    print("¿Congelado (exe)?", enpaquetado())
    print("Carpeta de recursos:", carpeta_recursos())
    print("Carpeta de datos:   ", carpeta_datos())
    print(".env ->", ruta_recurso(".env"))
    print("claves.dat ->", ruta_claves())
    print("estado_avatar.json ->", ruta_dato("estado_avatar.json"))
    print("audio ->", ruta_audio_temporal())
