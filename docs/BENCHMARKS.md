# Mediciones del laboratorio

## Control histórico

La tabla resume un CSV local del 25 al 27 de diciembre de 2026. Se agruparon las filas por perfil con el cargador desconectado y se promediaron las lecturas de potencia. El registro pertenece a la versión anterior y terminó antes de compilar los ejecutables encontrados en el laboratorio.

| Perfil anterior | Muestras | MHz informados | Media aritmética |
|---|---:|---:|---:|
| DcCryoClamp | 1304 | 1303 | 9,10 W |
| DcCryoSurvival | 40 | 902 | 7,08 W |
| DcCryoOptimal | 1 | 1604 | 8,24 W |

En 1344 de las 1345 muestras en batería se informaron como máximo 1303 MHz. El archivo contiene pausas entre sesiones y valores repetidos. La distribución de muestras no permite inferir duración total ni atribuir ahorro a un perfil.

## Primera verificación de Omni

El 27 de diciembre se verificó el binario Framework x64 en un HP EliteBook 840 G3 con Intel Core i7-6600U y WSL2. En una muestra con alimentación externa, tanto la vista previa como la tarea instalada comunicaron 2607 MHz por procesador lógico, 11566 mV de paquete, 3855,33 mV de media en tres celdas, 30,69 % de carga y relación plena/diseño de 74,26 %. El plan activo siguió siendo Equilibrado. Windows informó 2808 MHz como máximo y la placa identifica 2600 MHz como base. Se comprobaron los cuatro perfiles DC en una copia desechable.

No hay medición de potencia en descarga, temperatura de zona ACPI ni autonomía con Omni en esta muestra. El equipo no ofreció datos de carga OEM a la consulta. Los tiempos de respuesta a entrada, reanudación de aplicaciones y recuperación de brillo requieren instrumentación adicional. El proyecto no ha establecido una mejora porcentual frente al control.

## Prueba física en batería

El mismo equipo se desconectó del cargador el 27 de diciembre. La tarea se mantuvo en ejecución. El monitor vio los tres perfiles por actividad y la secuencia CryoDeep → Burst. Una señal de compilación de WSL coincidió con Flow → Burst → Flow. Tras reconectar, Windows volvió al GUID original del plan Equilibrado y retiró el duplicado.

| Estado del gobernador | Lecturas | MHz de Win32_Processor | Intervalo observado de descarga del paquete |
|---|---:|---:|---:|
| Burst | 4 | 2607 | 9,577 a 14,173 W |
| Flow | 2 | 1805 | 12,752 a 14,173 W |
| CryoDeep | 2 | 1002 | 9,577 a 13,501 W |

El muestreo se hizo con consultas CIM consecutivas a BatteryStatus, WmiMonitorBrightness y Win32_Processor. Son ocho lecturas irregulares con retardos y valores repetidos. La batería y el procesador se consultan por separado y pueden pertenecer a distintos instantes. Estos datos confirman la variación de frecuencia y la recuperación tras el reposo. La potencia se solapa entre modos. Faltan ciclos comparables de descarga, mediciones térmicas y una prueba de autonomía completa.

## Comprobación del panel

Un ensayo independiente sobre el panel activo leyó 100 %, redujo a 85 % y recuperó 100 %. La llamada de restauración WMI tardó 26,136 s. Incluso conservando la conexión, otra escritura al mismo nivel tardó 11,858 s. La versión revisada omite la atenuación si el proveedor tarda 250 ms o más en la lectura inicial. En el ensayo de la protección el panel permaneció al 100 % y se confirmó que el control se omitió. El ensayo de hardware en `tests/PanelProbe.cs` es manual y se excluye de CI. Guarda el brillo inicial para recuperarlo al salir. El código de salida 2 indica que la atenuación se omitió o no está disponible.

## Protocolo de comparación

1. Registrar versión, plan y firmware, temperatura ambiental, nivel de batería, brillo, red, monitor y aplicaciones abiertas. Usar el mismo rango de carga y dejar estabilizar la máquina.
2. Alternar el plan de control y Omni en orden AB/BA. Repetir cada condición al menos tres veces. Separar lectura, compilación con las mismas fuentes, navegación local y reposo. Evitar dos gobernadores simultáneos.
3. Conservar localmente tiempo monotónico, fuente, mW de descarga, mV, porcentaje, perfil, temperatura disponible y MHz por procesador lógico. Integrar los W por tiempo, excluyendo cambios de fuente, huecos y lecturas inválidas. Informar Wh, duración, mediana y rango por condición.
4. Medir por separado el evento de entrada, la petición de cambio y la frecuencia observada. Informar p50 y p95. Medir también el coste de los monitores. Contrastar la autonomía estimada con un ciclo observado.
5. Volver al plan inicial y comprobar pantalla, aplicaciones y ausencia de límites sobrantes. Compartir solo agregados que no identifiquen usuarios ni rutas privadas.
