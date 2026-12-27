# Arquitectura de CryoCore Omni

## Ruta de decisión

La tarea se ejecuta en la sesión interactiva. `GetLastInputInfo` devuelve el último evento de esa sesión. La resta de contadores de 32 bits admite el desbordamiento. El bucle normal espera 80 ms y deja el trabajo lento de sensores y pantalla en hilos separados. El intervalo de muestreo y el tiempo hasta que el hardware responde son magnitudes distintas.

| Condición, por orden | Modo | Petición |
|---|---|---|
| Cargador o alimentación desconocida | AC | Retirar el plan temporal |
| Caída de tensión estimada con celdas conocidas | Shield | 50 % de la base |
| Entrada hace menos de 4 s o señal de compilación | Burst | Permitir el 100 % y quitar el techo en MHz |
| De 4 a 22 s sin actividad | Flow | 68 % de la base |
| Más de 22 s | CryoDeep | 38 % de la base |

La base procede de la frecuencia nominal incluida en el nombre de la CPU, cuando existe, o de los valores publicados por Windows. `CallNtPowerInformation` consulta MHz por procesador lógico. La frecuencia máxima comunicada puede diferir del turbo real. La preferencia energética y el modo autónomo se envían al administrador de energía de Windows, que decide la actuación de HWP o CPPC. Se detectan las clases de eficiencia mediante los CPU sets de Windows. En un sistema híbrido se solicita [preferencia por núcleos eficientes](https://learn.microsoft.com/windows-hardware/customize/power-settings/configuration-for-hetero-power-scheduling-schedulingpolicy) durante el ahorro. La compatibilidad de cada combinación de CPU y firmware requiere ensayo.

El primer cambio en batería duplica el plan activo. El diario en `%LOCALAPPDATA%\CryoLab\Omni` guarda los dos GUID antes de activar la copia. Al recuperar, se respeta un plan que el usuario haya seleccionado entretanto. La salida ordenada y `--restore` revierten los cambios. Tras una terminación abrupta se intenta recuperar al reiniciar. Las restricciones de grupo u OEM pueden rechazar parámetros.

## Batería, frecuencia y temperatura

SetupAPI enumera baterías del sistema. Se consulta la primera disponible con los IOCTL de [la interfaz de batería de Windows](https://learn.microsoft.com/en-us/windows/win32/power/enumerating-battery-devices). Los valores son del paquete y dependen del controlador ACPI. Las unidades relativas se excluyen del cálculo de potencia. El algoritmo usa estas relaciones durante descarga.

- Corriente en A = potencia en mW / tensión en mV.
- Resistencia aparente en mΩ = |ΔmV| / |ΔA| si la tensión y la corriente se mueven en sentidos opuestos. Se exigen al menos 120 mA y 10 mV de variación, con muestras separadas por un máximo de 10 s. La estimación vence a los 30 s.
- Tensión de circuito abierto estimada en mV = tensión bajo carga + I × R. La disipación estimada en W es I² × R / 1000 para R en mΩ.
- La tensión media de celda se calcula con el número de celdas en serie confirmado por el operador. El perfil experimental Shield entra bajo 3350 mV si la estimación en vacío alcanza ese valor. Sale al recuperarse a 3430 mV o al invalidarse la medición. Son umbrales experimentales del laboratorio, con histéresis. La seguridad eléctrica depende del controlador de batería y del fabricante.

La relación entre capacidad plena y de diseño estima capacidad retenida. La autonomía divide energía restante por potencia instantánea. Las zonas térmicas ACPI pueden corresponder a ubicaciones distintas del procesador. El radar etiqueta la fuente y omite los datos ausentes. El límite de carga OEM se consulta en modo de lectura.

## Procesos y temporizadores

El modo opcional de congelación solo incluye familias de navegadores y mensajería indicadas en `AppFreezer.cs`. Verifica sesión, SID, PID, nombre e instante de creación con el mismo handle de proceso. Guarda el registro antes de suspender. El latido libera las aplicaciones durante al menos 100 ms cada 30 s. Al volver al primer plano las despierta en el siguiente sondeo, con espera nominal de 25 ms. `NtSuspendProcess` y `NtResumeProcess` son interfaces NT internas. Un bloqueo del proceso o la terminación entre escritura y suspensión exige comprobar manualmente el estado. No se garantiza continuidad de conexiones ni reanudación en 2 ms.

El límite opcional usa un Job Object compartido de 2 % para auxiliares elegibles de indexación y compatibilidad del usuario. Las tareas de mantenimiento de Windows quedan excluidas. Al volver a AC se retira el límite. La pertenencia a un job puede persistir durante la vida del proceso.

El reposo de la CPU depende de las interrupciones, el trabajo y los temporizadores. La resolución NT global por sí sola no identifica al solicitante ni prueba la residencia en C-states. El gobernador aplica [EcoQoS](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setprocessinformation) a su propio proceso en batería. El diagnóstico complementa la lectura con el informe XML de powercfg. El reparto de mW del radar multiplica la potencia total del paquete por la fracción de tiempo de CPU. Pantalla, GPU y almacenamiento hacen que esta aproximación tenga error.

## Periféricos

En batería se solicita [HIPM y DIPM](https://learn.microsoft.com/en-us/windows-hardware/customize/power-settings/disk-settings-link-power-management-mode---hipm-dipm) con el índice 2 y se configuran dos tiempos de inactividad NVMe de 100 y 1000 ms con tolerancias de 15 y 100 ms. [StorNVMe](https://learn.microsoft.com/en-us/windows-hardware/design/component-guidelines/power-management-for-storage-hardware-devices-nvme) selecciona el estado disponible según la latencia. La numeración PS3/PS4 depende del dispositivo. El programa evita activar APST a la fuerza en firmware.

Se ensaya 60 Hz con la misma geometría y profundidad de color en la pantalla principal. El brillo del primer panel activo compatible baja un 15 % a los 40 s, con un mínimo del 10 % y sin subir un brillo ya menor. Framework utiliza el cliente WMI de Windows directamente. Native AOT consulta CIM mediante PowerShell. Si la lectura tarda 250 ms o más, se omite la atenuación durante la sesión. Una escritura lenta inhibe nuevos cambios después de la recuperación. La latencia final depende del proveedor. Se conserva una intervención manual sobre brillo o frecuencia siempre que se pueda detectar.

## WSL y memoria

El agente transmite la presencia de compiladores con la fecha de modificación de `build`. El host descarta señales de antigüedad superior o igual a tres segundos y fechas futuras. Publica su modo en `host`. Solo se intercambian estos indicadores. Un servidor de desarrollo de larga duración puede prolongar Burst. La detección depende del nombre del comando.

En WSL2 con systemd y la instalación de Windows predeterminada, desde el repositorio y con la interoperabilidad de PowerShell habilitada, se puede registrar el agente para el usuario.

```bash
mkdir -p ~/.config/cryolab ~/.config/systemd/user
app=$(powershell.exe -NoProfile -Command '$env:LOCALAPPDATA' | tr -d '\r')
printf 'CRYOLAB_BRIDGE="%s/CryoLab/Omni"\n' "$(wslpath -u "$app")" > ~/.config/cryolab/bridge.env
install -m 644 scripts/cryowsl.service ~/.config/systemd/user/
systemctl --user daemon-reload
systemctl --user enable --now cryowsl.service
```

Antes de quitar Omni en Windows usa `systemctl --user disable --now cryowsl.service`. Para borrar también la configuración creada, retira la unidad y el archivo de entorno indicados y recarga el administrador de usuario.

El modo opcional `--drop-caches` exige WSL2, root, directorio explícito, 120 s sin compilaciones, carga baja y señal reciente de CryoDeep. Ejecuta sync y descarta la caché de páginas una vez por ciclo. Puede penalizar lecturas posteriores y la devolución de RAM al anfitrión depende de WSL. El servicio normal funciona sin privilegios y deja la caché intacta.
