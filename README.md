# CryoLab · CryoCore Omni

[![CI](https://github.com/itzhiarayuro/CryoLab/actions/workflows/ci.yml/badge.svg)](https://github.com/itzhiarayuro/CryoLab/actions/workflows/ci.yml)
[![MIT](https://img.shields.io/badge/license-MIT-167c62)](LICENSE)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4)](docs/ARCHITECTURE.md)

**Gobernador de energía para Windows y WSL2 sin instalar controladores.** CryoCore Omni deja libre el turbo al escribir o compilar. En batería reduce la frecuencia máxima durante las pausas de lectura y el reposo. El plan del usuario se conserva para volver a él.

```text
  teclado / ratón ──┐                                   ┌─ plan DC temporal
  compilación WSL ⇄ ├─ decisión ─ Burst / Flow / Deep ──┼─ pantalla y disco
  batería ACPI ─────┘              └─ Shield             └─ radar y diagnóstico
```

## Probar sin instalar

En Windows x64, desde una copia del repositorio en PowerShell 5.1 o superior.

```powershell
.\scripts\build.ps1 -Test
.\artifacts\legacy\CryoCore.exe --status
.\artifacts\legacy\CryoCore.exe --top
```

El radar usa **Espacio** para pausar y **Q** para salir. Muestra una predicción si el servicio está detenido. Las cifras en mW por proceso son estimaciones basadas en tiempo de CPU. Los sensores ausentes aparecen como `n/a`. La [bitácora del laboratorio](docs/BENCHMARKS.md) separa las observaciones del equipo de las pruebas con datos sintéticos.

## Instalar y deshacer

```powershell
.\scripts\install.ps1 -DryRun
.\scripts\install.ps1
C:\CryoLab\Omni\quick-status.bat
```

La instalación desde fuentes usa el compilador de .NET Framework x64 incluido en Windows. Solicita elevación para el respaldo y el registro de una tarea interactiva de privilegios limitados. Se inicia al entrar a Windows y continúa al desconectar el cargador. El instalador conserva el plan y los archivos anteriores en `C:\CryoLab\Backups`. Si ya existe el gobernador Skylake, conecta el cargador y usa `-ReplaceLegacy`. Agrega `-Cells 3` solo para un paquete confirmado de tres celdas en serie. Sin este dato se omite la decisión basada en voltaje por celda.

```powershell
# Detener la sesión y recuperar plan, pantalla y aplicaciones
C:\CryoLab\Omni\CryoCore.exe --restore
# Quitar la tarea y recuperar el gobernador anterior si estaba activo
C:\CryoLab\Omni\uninstall.ps1
```

El instalador preserva los ajustes que existían antes de Omni, incluidas las modificaciones hechas por otras herramientas. Los binarios Native AOT disponibles como artefactos de CI se ejecutan directamente en su arquitectura. El instalador desde fuentes requiere Windows x64.

## Controles

| Comando | Uso |
|---|---|
| `--status` | Estado del gobernador, energía, frecuencias por procesador lógico y estimación de autonomía |
| `--top` | Radar interactivo con muestreo continuo, temperatura de zona ACPI cuando esté disponible y tabla por proceso |
| `--daemon` | Control para la sesión actual. Evita ejecutar dos gobernadores a la vez |
| `--check-plan` | Prueba los perfiles sobre un duplicado desechable sin activarlo, con Omni detenido |
| `--forensics` | Resolución NT y solicitudes atribuibles de 1 ms en una muestra de cinco segundos. Requiere elevación |
| `--bios-care` | Consulta de solo lectura para HP, Lenovo y Dell. Verifica el límite de carga en el equipo |
| `--restore` | Detención cooperativa y recuperación de cambios registrados |

La atenuación automática de pantalla se omite cuando el proveedor de brillo responde con lentitud. La suspensión de aplicaciones (`--daemon --freeze`) y el límite del 2 % para procesos auxiliares (`--daemon --jail`) son experimentales y opcionales. La suspensión puede afectar llamadas, pestañas, descargas y conexiones. Guarda el trabajo antes de ensayarla. El diario local usa la hora de creación para distinguir procesos que reutilizan un PID.

## WSL2

Dentro de la distribución, ejecuta `bash /mnt/c/CryoLab/Omni/cryowsl-agent.sh`. El agente avisa al host cuando detecta una compilación. Lee el estado que devuelve Windows. El modo predeterminado respeta la caché. La [arquitectura](docs/ARCHITECTURE.md) describe el servicio opcional, el protocolo y las restricciones de la recuperación de memoria.

## Desarrollo

```sh
dotnet run --project tests/CryoCore.Tests -c Release
bash tests/wsl.sh
```

En Windows, `tests\install.ps1` prueba el respaldo y simula el ciclo de instalación. CI compila el código compartido con Framework y publica Native AOT para .NET 8 y 9 en Windows x64 y ARM64. Una etiqueta de versión `v*` vuelve a ejecutar las pruebas y crea los paquetes con sumas SHA-256.

[Arquitectura](docs/ARCHITECTURE.md) · [Mediciones](docs/BENCHMARKS.md) · [Comparativa](docs/COMPARISON.md) · [Licencia MIT](LICENSE)
