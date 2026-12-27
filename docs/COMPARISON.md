# Guía de elección

| Herramienta | Entorno | Uso principal |
|---|---|---|
| [CryoLab](../README.md) | Windows, WSL2 opcional | Cambiar el perfil DC por actividad interactiva y señales de compilación. Inspeccionar la batería |
| [ThrottleStop](https://www.techpowerup.com/download/techpowerup-throttlestop/) | Windows en equipos Intel compatibles | Investigar y ajustar límites del procesador y causas de reducción de frecuencia |
| [Process Lasso](https://bitsum.com/) | Windows | Aplicar reglas de prioridad y afinidad a procesos y administrar la capacidad de respuesta |
| [auto-cpufreq](https://github.com/AdnanHodzic/auto-cpufreq) | Linux | Ajustar el gobernador de CPU de Linux según carga y alimentación |

Estas descripciones indican objetivos. La compatibilidad depende del equipo y la versión. El agente Linux de CryoLab comunica trabajo al anfitrión Windows. Evita ejecutar a la vez dos herramientas que cambien el mismo plan de energía. Las cifras de ahorro requieren una prueba en la misma máquina y con la misma carga.
