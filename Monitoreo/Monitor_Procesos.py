_procesos_cache: dict = {}


def procesos_principales(top_n: int = 5, ordenar_por: str = "cpu") -> list[dict]:
    try:
        import psutil
    except ImportError:
        return []

    pids_actuales = set(psutil.pids())

    for pid in list(_procesos_cache):
        if pid not in pids_actuales:
            del _procesos_cache[pid]

    resultados = []
    for pid in pids_actuales:
        proceso = _procesos_cache.get(pid)

        if proceso is None:
            try:
                proceso = psutil.Process(pid)
                proceso.cpu_percent(interval=None)
                _procesos_cache[pid] = proceso
            except (psutil.NoSuchProcess, psutil.AccessDenied):
                pass
            continue

        try:
            resultados.append({
                "pid": pid,
                "nombre": proceso.name(),
                "cpu_pct": round(proceso.cpu_percent(interval=None), 1),
                "memoria_pct": round(proceso.memory_percent(), 1),
            })
        except (psutil.NoSuchProcess, psutil.AccessDenied):
            continue

    clave = "cpu_pct" if ordenar_por == "cpu" else "memoria_pct"
    resultados.sort(key=lambda p: p[clave], reverse=True)
    return resultados[:top_n]


if __name__ == "__main__":
    import time

    print("Primera lectura (ceba la medición):")
    print(procesos_principales())

    print("Esperando 2 segundos...")
    time.sleep(2)

    print("Segunda lectura:")
    for p in procesos_principales(top_n=5, ordenar_por="cpu"):
        print(p)