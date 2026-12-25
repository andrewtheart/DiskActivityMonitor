---
lang: es
pagetitle: Ayuda de Disk Activity Monitor
---

# Guía de ayuda de Disk Activity Monitor {#disk-activity-monitor-help-guide}

Esta guía trata la instalación, el uso diario, las alertas, el diagnóstico del estado de las unidades, la búsqueda del TBW nominal, la interfaz de línea de comandos, el mantenimiento, la solución de problemas y las compilaciones de versiones.

En el panel de la bandeja, selecciona el botón **?** de la parte superior para abrir esta guía en una ventana modal. La compilación convierte este origen Markdown en un `HELP.html` navegable y con estilo; los vínculos externos se abren en el explorador predeterminado y `Esc` cierra la ventana modal.

Para obtener detalles de la arquitectura y orientados a colaboradores, consulta [README.md](../../README.md). Para ver notas específicas del instalador, consulta [installer/README.md](../../installer/README.md).

## Contenido {#contents}

- [Qué mide Disk Activity Monitor](#what-disk-activity-monitor-measures)
- [Instalar e iniciar](#install-and-start)
- [Recorrido por el panel](#dashboard-tour)
- [Resistencia del SSD y vida útil consumida](#ssd-endurance-and-drive-life-used)
- [Búsqueda del TBW nominal](#rated-tbw-lookup)
- [Alertas, descarte y posposición](#alerts-dismissal-and-snoozing)
- [Análisis SMART en vivo](#live-smart-scan)
- [Principales solicitudes de escritura por aplicación](#top-application-write-requests)
- [Reglas de suspensión automática](#auto-suspend-rules)
- [Idioma](#language)
- [Referencia de la configuración](#settings-reference)
- [Guía de la línea de comandos](#command-line-guide)
- [Archivos, privacidad y copia de seguridad](#files-privacy-and-backup)
- [Solución de problemas](#troubleshooting)
- [Desinstalar y restablecer](#uninstall-and-reset)
- [Flujos de trabajo de desarrollo y publicación](#developer-and-release-workflows)

---

## Qué mide Disk Activity Monitor {#what-disk-activity-monitor-measures}

Disk Activity Monitor combina varios orígenes de datos de Windows:

- Los **contadores de rendimiento de disco físico** proporcionan el tráfico real de lectura/escritura que llega a cada disco.
- Los **eventos FileIO de ETW del kernel** atribuyen a los procesos las solicitudes lógicas de E/S de archivos.
- Los **datos de almacenamiento/WMI de Windows** identifican los discos, el tipo de medio, las asignaciones de volúmenes, el estado y la información de confiabilidad.
- La **telemetría SMART/NVMe** proporciona las escrituras totales, el desgaste, la temperatura, la capacidad de reserva, los errores de medio, los apagados no seguros y campos relacionados cuando se admiten.
- El **evento 11 de Disk del registro System de Windows** revela errores recurrentes en la ruta de la controladora que pueden indicar inestabilidad del cable, el puerto, la alimentación, la carcasa o la controladora.

Dos cifras que parecen similares tienen significados distintos:

1. Las **escrituras por disco** son tráfico del dispositivo físico y son el dato de referencia para el seguimiento de la resistencia del SSD.
2. Las **escrituras por proceso** son solicitudes lógicas de escritura de archivos que hace el software. La caché, la combinación de escrituras, los datos sobrescritos y la actividad en varios discos pueden hacer que estos totales difieran de las escrituras físicas en disco.

El recopilador agrega las muestras en intervalos de SQLite de un minuto. Después, el panel agrupa esos intervalos en vistas por hora, por día y por semana.

### Unidades {#units}

Todos los tamaños de datos y velocidades de transferencia usan unidades decimales del SI, la misma convención que las capacidades
de las unidades y los TBW nominales de los fabricantes: 1 KB = 1000 bytes, 1 MB = 1 000 000 bytes, 1 GB = 10^9 bytes y
1 TB = 10^12 bytes. Por tanto, las escrituras totales se pueden comparar directamente con un TBW nominal. Las opciones
de tamaño, como los umbrales de las alertas de escritura, el mínimo de ruido por proceso, el mínimo por archivo, la
advertencia de tamaño de la base de datos y el tamaño máximo del instalador, usan las mismas unidades. Las únicas excepciones
son los dos límites de memoria del seguimiento en vivo, que se indican en KiB (1 KiB = 1024 bytes).

Las versiones anteriores a la 1.4.18 mostraban cantidades binarias con etiquetas decimales, así que las mismas escrituras
totales parecían un 9 % menores en TB, y un umbral de `10` GB significaba en realidad 10,74 GB decimales.
Los valores de umbral de la configuración existente se conservan tal como se escribieron y ahora significan la cantidad decimal mostrada.

---

## Instalar e iniciar {#install-and-start}

### Recomendado: instalador autónomo {#recommended-self-contained-installer}

Descarga el instalador adecuado de la [última versión de GitHub](https://github.com/andrewtheart/DiskActivityMonitor/releases/latest):

- `DiskActivityMonitor-Setup-<version>-x64.exe` para los equipos Windows normales de 64 bits.
- `DiskActivityMonitor-Setup-<version>-x86.exe` para Windows de 32 bits.

El instalador es autónomo; el equipo de destino no necesita un runtime de .NET instalado por separado. Instala:

- El servicio de Windows `DiskActivityMonitor`, que se ejecuta como LocalSystem y se inicia automáticamente.
- El panel de la bandeja.
- La integración con el menú Inicio y, opcionalmente, el inicio al iniciar sesión.

### Reinstalar o actualizar {#reinstalling-or-upgrading}

El programa de instalación detiene la bandeja en ejecución, detiene y anula el registro del servicio existente, espera hasta que Windows
haya quitado realmente el registro, reemplaza los archivos y vuelve a registrar el servicio. Si la
instalación se anula después de anular el registro del servicio, el programa de instalación restaura el registro a partir del
binario del servicio que siga en el disco.

Cuando hay datos anteriores, se te hacen dos preguntas. Ambas ofrecen los mismos dos botones:
**Eliminar los datos existentes** a la izquierda y **Conservar los datos existentes** a la derecha; conservar
tiene el foco como opción predeterminada.

1. **Configuración**: conserva tus umbrales, preferencias y credenciales de API existentes, o empieza con
   los valores predeterminados.
2. **Base de datos**: conserva tu historial de supervisión o empieza una base de datos nueva y vacía. La pregunta muestra la
   ruta de la base de datos, su tamaño, cuándo empezó la recopilación y cuándo se actualizó por última vez. Si eliges
   eliminar, el `diskactivity.db` existente y sus archivos de diario `-wal`/`-shm` se cambian de nombre a
   `diskactivity-replaced-<timestamp>.db` en la misma carpeta, así que en realidad no se borra nada y
   puedes quitar o volver a revisar el archivo tú mismo.

Las dos preguntas se omiten cuando el programa de instalación se ejecuta con `/SUPPRESSMSGBOXES`; en ese caso se aplican los valores predeterminados
(conservar la configuración y conservar la base de datos).

### Inicio en desarrollo {#development-launch}

Desde la raíz del repositorio:

```powershell
.\run.ps1
```

Forzar primero una compilación:

```powershell
.\run.ps1 -Build
```

O iniciar por separado los procesos de desarrollo del servicio y de la bandeja:

```powershell
.\scripts\run-dev.ps1
```

Ejecutar el recopilador sin elevación se admite para el desarrollo, pero es posible que la atribución de procesos de ETW y algunos datos SMART o de confiabilidad no estén disponibles. En ese caso, el recopilador recurre a los contadores de E/S de procesos de Win32, más amplios.

### Instalación del servicio mediante script {#scripted-service-installation}

Desde un símbolo del sistema de PowerShell con privilegios elevados en la raíz del repositorio:

```powershell
.\scripts\install.ps1
```

Esto publica los archivos provisionales en el directorio `publish` del repositorio, copia los archivos ejecutables en el directorio `%ProgramFiles%\Disk Activity Monitor Dev` protegido por ACL, vuelve a crear el servicio desde esa ruta protegida, lo inicia, agrega un acceso directo de inicio y abre el panel.

---

## Recorrido por el panel {#dashboard-tour}

### Encabezado {#header}

- **Selector de disco:** elige un disco físico o **Todos los discos**. Las unidades que el recopilador ve en este momento
  aparecen primero y, entre ellas, primero los SSD. La primera vez que se abre, el panel selecciona el SSD que
  contiene Windows, si lo hay. El modo de todos los discos suma los valores del resumen, la tendencia y el
  rendimiento; el gráfico en vivo conserva series de lectura/escritura separadas para cada disco. El desgaste SMART, el porcentaje
  de TBW y el tiempo hasta el TBW siguen siendo por unidad, porque esos valores de estado no se pueden combinar con seguridad.
- **Unidades que se reemplazan o se desconectan:** el historial, los totales de por vida y la configuración de TBW y de alertas
  de cada unidad pertenecen a la unidad física, que se reconoce por el identificador que Windows notifica para ella, no
  por su número de disco de Windows, que puede cambiar tras volver a conectarla o reiniciar. Una unidad que ya
  no está conectada conserva su historial y aparece como **no conectada**; otra unidad que
  reciba su antiguo número de disco empieza con su propio historial y su propia configuración.
- **Actualizar:** vuelve a leer los datos actuales de inmediato.
- **Configuración:** cambia entre el panel y la configuración editable.

### Tarjetas de resumen {#summary-cards}

Las tarjetas muestran:

- Las escrituras de hoy.
- Las escrituras de las últimas 24 horas.
- Las escrituras de los últimos siete días.
- El tiempo estimado hasta el TBW nominal configurado al ritmo de escritura reciente.

### Panel de resistencia del SSD {#ssd-endurance-panel}

Este panel muestra:

- El TBW nominal o el intervalo de valores configurado.
- La vida útil consumida.
- Los bytes escritos/leídos totales cuando la unidad los expone.
- El tiempo hasta el TBW nominal.
- Las escrituras medias recientes por hora, por día y por semana.

### Gráfico de tendencia {#trend-chart}

La línea **Total escrito a lo largo del tiempo** puede mostrar:

- **1 h:** la última hora.
- **24 h:** el último día.
- **7 d:** la última semana.
- **30 d:** el último mes.
- **Personalizado:** fechas **Desde** y **Hasta** que eliges tú. La fecha final está incluida; si eliges hoy,
  termina en la hora actual.

La tarjeta indica el aumento absoluto en el intervalo y un ritmo medio por hora, por día o por semana.
El gráfico elige automáticamente puntos a escala de minuto, de hora o de día para que los intervalos largos sigan siendo legibles.
Apunta al gráfico y usa la rueda del mouse o un gesto de desplazamiento del panel táctil para pasar a ventanas de tiempo más cortas o
más largas. El gráfico de actividad en vivo admite el mismo gesto dentro de su ventana de retención
configurada. Mantén el puntero sobre un vértice de la línea para ver su marca de tiempo local exacta y su valor numérico. Las barras y
los segmentos de los gráficos de anillo muestran la misma información sobre herramientas con el valor exacto.

Cuando el disco notifica los bytes escritos totales mediante SMART/NVMe, el extremo actual de la línea se
ancla a ese valor de la unidad. Los valores anteriores se reconstruyen restando las escrituras físicas que
registró el recopilador. Si las escrituras totales no están disponibles, la línea es el total acumulado de escrituras
físicas registrado desde que empezó la supervisión. Un período en el que el servicio o el equipo estaban detenidos es
desconocido; el gráfico no inventa escrituras ni las reparte por ese hueco.

### Rendimiento {#throughput}

La tarjeta de rendimiento muestra la media, la mediana y los MB/s del minuto de mayor actividad para 1 hora, 24 horas, 7 días o 30 días.

La media y la mediana solo usan los minutos en los que el recopilador estaba supervisando de verdad y leyó los contadores de todos
los discos seleccionados. Un minuto supervisado sin actividad de disco cuenta como cero; un minuto perdido
porque el servicio o el equipo estaban detenidos, o porque no se pudieron leer los contadores de un disco seleccionado,
no cuenta. La tarjeta muestra la cobertura de supervisión del período seleccionado. Cuando la cobertura alcanza el
umbral de cobertura alta configurado, también muestra una media por calendario. Por debajo de ese umbral,
la media por calendario no se muestra, en lugar de tratar el tiempo que falta como inactivo.

### Apariencia de los gráficos y paneles contraíbles {#chart-appearance-and-collapsible-panels}

Haz clic con el botón derecho en un gráfico del panel y elige **Configurar gráfico** para editar los colores de sus series visibles.
El gráfico en vivo ofrece un color de lectura y otro de escritura para cada disco seleccionado; las métricas agregadas tienen
su propio color. Escribe un color hexadecimal de seis dígitos o usa el selector de colores de Windows. Estos cambios se
guardan para el usuario actual de Windows.

Cada tarjeta de primer nivel del panel y de la configuración tiene un pequeño botón de flecha en la esquina superior derecha. Al contraer una tarjeta,
su título sigue visible y el estado se recuerda para el usuario actual de Windows.

### Procesos y Centro de alertas {#processes-and-alert-center}

- **Principales solicitudes de escritura por aplicación** clasifica las escrituras lógicas por proceso en el intervalo de tiempo seleccionado.
- **Centro de alertas** muestra las alertas no descartadas de la última hora.
- **Buscar alertas** filtra las filas visibles del Centro de alertas por título o mensaje; la búsqueda no distingue mayúsculas de minúsculas.
- **Todas las alertas** abre el historial completo de alertas conservado, incluidos los registros descartados.

### Comportamiento de la bandeja {#tray-behavior}

Cerrar el panel lo oculta; la recopilación continúa. Usa el icono de la bandeja para volver a abrirlo. El menú de la bandeja incluye:

- Abrir el panel.
- Abrir la carpeta de datos.
- Salir.

Salir de la bandeja no detiene el servicio de Windows.

### Unidades supervisadas {#monitored-drives}

**Configuración -> Unidades supervisadas** muestra todas las unidades registradas. Solo se supervisan las
marcadas. Mientras no elijas, decide el tipo de la unidad:

- Las unidades SSD, incluidas las Optane, se supervisan.
- Los discos duros, los discos virtuales y las unidades de medio desconocido no se supervisan. Un disco
  virtual es el que proporciona un programa: un disco RAM o un VHD montado. Muchas unidades USB son de medio
  desconocido, así que marca tú mismo la que sea una SSD.
- La unidad desde la que se ejecuta Windows se supervisa, sea del tipo que sea.

Para averiguar el tipo no se leen ni se escriben datos en la unidad. Las disqueteras y las unidades ópticas no
aparecen, porque Windows no mantiene contadores de disco físico para ellas.

Guarda los cambios para aplicarlos. Mientras una unidad no se supervisa:

- El recopilador no registra sus lecturas ni sus escrituras ni lee sus datos SMART, y no se generan alertas de
  la unidad ni de errores de controladora. En el caso de los datos SMART, el cambio se aplica en el siguiente
  análisis de unidades, en un plazo de cinco minutos.
- Los archivos de sus letras de unidad no cuentan en los totales por proceso ni en el historial por archivo.
  Esto requiere ETW: los contadores de Win32 de reserva no saben en qué unidad escribe un proceso.
- **Todos los discos** y la información sobre herramientas de la bandeja incluyen solo las unidades
  supervisadas. Selecciona la propia unidad para ver el historial ya registrado; no se elimina nada.
- El tiempo que pasa fuera de la supervisión cuenta como no supervisado, no como inactivo, así que su ritmo
  de escritura sigue siendo correcto cuando vuelves a supervisarla.

Se sigue preguntando a Windows qué unidades están presentes, así que la unidad permanece en las listas.
**Ejecutar análisis SMART en vivo** desde una de sus alertas anteriores sí la lee.

---

## Resistencia del SSD y vida útil consumida {#ssd-endurance-and-drive-life-used}

### TBW nominal {#rated-tbw}

TBW significa **terabytes escritos** (terabytes written), el valor de resistencia de escritura que indica el fabricante. Configura un valor para cada SSD siempre que puedas. Cuando el valor es desconocido, el panel usa e indica una **estimación de 150 a 600 TBW** conservadora.

Un valor puede ser:

- Un valor único, como `600 TBW`.
- Un intervalo inferior/superior cuando el modelo exacto o la capacidad son inciertos.

La configuración ofrece una elección explícita entre **Valor único** e **Intervalo de valores**. El modo de intervalo requiere un máximo mayor que el mínimo. En el panel, los intervalos siempre se muestran de menor a mayor, por ejemplo `Vida útil consumida: 3 % a 10 %`.

### Precisión de la vida útil consumida {#drive-life-used-precision}

Cuando están disponibles tanto la telemetría de escrituras totales como un TBW nominal, la vida útil consumida se calcula así:

$$
\text{Vida útil consumida} = \frac{\text{Bytes escritos totales}}{\text{TBW nominal en bytes}} \times 100
$$

El panel muestra hasta dos decimales. Por ejemplo, puede mostrar `~10,38 %`.

Muchas unidades solo exponen su campo nativo de desgaste SMART como un número entero. Cuando el TBW
nominal de esta unidad está configurado, el cálculo preciso de escrituras totales/TBW es la cifra principal y el
valor SMART en porcentaje entero se muestra como contexto. Cuando el valor nominal es solo el intervalo
predeterminado supuesto, la cifra principal es el desgaste SMART propio de la unidad, y la proporción del intervalo
supuesto se muestra como contexto, porque un valor genérico no es una prueba sobre esta unidad. Si las escrituras
totales no están disponibles, el panel usa el valor de desgaste SMART en porcentaje entero de la unidad; si el desgaste SMART
no está disponible, usa las escrituras totales frente al valor nominal que esté en vigor.

### Advertencias sobre las estimaciones {#projection-caveats}

El valor estimado de años hasta el TBW usa la media reciente por tiempo supervisado y solo se muestra cuando
la cobertura de supervisión reciente alcanza el umbral de cobertura alta configurado. Esto evita que una larga
detención del servicio haga que la vida útil de la unidad parezca artificialmente larga. No es una predicción de fallos ni un
cálculo de garantía. Los cambios en la carga de trabajo pueden cambiar mucho la estimación.

La cobertura de una unidad solo cuenta los minutos en los que se leyeron los contadores de rendimiento de esa unidad.
Si Windows deja de devolver lecturas de una unidad mientras el recopilador sigue en ejecución, esos minutos
faltan para esa unidad en lugar de contar como inactivos: reducen su cobertura, y su ritmo de escritura se
calcula a partir de los minutos en los que se midió. Una unidad conectada pero inactiva sigue teniendo cobertura
completa, porque sus contadores devuelven lecturas de cero válidas. De una unidad desconectada no se
espera ninguna lectura, así que su ausencia no reduce la cobertura. Cuando una unidad pasa dos
minutos seguidos sin medirse, el servicio registra una advertencia con el nombre de la unidad y el error del contador, y otra
advertencia cuando se reanudan sus lecturas.

Cuando hay suficiente historial para la **Ventana de cobertura de resistencia** configurada, la cobertura reciente es un
valor móvil sobre ese número de días (7 de forma predeterminada, configurable entre 1 y 365). Cada nuevo minuto
supervisado también quita el minuto situado exactamente una ventana de cobertura antes. Por eso, la cobertura puede
quedarse igual mientras la supervisión está activa, cuando un minuto supervisado reemplaza a otro minuto
supervisado; aumenta cuando un minuto antiguo sin datos sale de la ventana. El panel muestra tanto el
porcentaje como los recuentos de minutos supervisados/solicitados para que este comportamiento sea visible.

### Alertas de resistencia {#endurance-alerts}

El perfil predeterminado se aplica a todos los SSD y tiene tres condiciones que se habilitan por separado:

- El **tiempo estimado hasta el límite de resistencia** baja de **1 año**.
- La **resistencia restante notificada por SMART** baja al **20 % o menos**. Solo usa el valor de desgaste
  SMART/NVMe propio de la unidad.
- Las **escrituras totales alcanzan el 80 % del TBW nominal** (intervalo aceptado: 1-1000 %). Con un intervalo
  de valores configurado, el porcentaje se mide con respecto al límite inferior. La configuración guardada por una versión
  anterior a la 1.4.18, cuando la condición de porcentaje restante también cubría el consumo del TBW, hereda esa
  elección: la condición solo se habilita si lo estaba la condición de porcentaje restante, con
  `100 - remaining%` (por ejemplo, un 5 % restante se convierte en el 95 % del TBW).

Cada condición usa la prueba más específica disponible:

| Condición | Origen, por orden de preferencia |
|---|---|
| Resistencia restante notificada por SMART | Solo el desgaste SMART de la unidad. Las unidades que no notifican desgaste nunca la activan. |
| Escrituras totales frente al TBW | El valor nominal configurado de esta unidad. El intervalo predeterminado supuesto solo se usa cuando la unidad no notifica desgaste SMART. |
| Tiempo estimado hasta el límite de resistencia | El valor nominal configurado de esta unidad; si no lo hay, el 100 % de desgaste SMART, extrapolado a partir del ritmo de desgaste de la unidad; y si no, el intervalo predeterminado supuesto. |

Las unidades NVMe siguen contando desgaste por encima del 100 % cuando superan su resistencia nominal (hasta el 255 %), y
esos valores se conservan: una unidad que indica un 115 % consumido tiene un 0 % restante.

La extrapolación SMART divide las escrituras totales entre el desgaste notificado. Como las unidades notifican porcentajes
enteros, la estimación se muestra como un intervalo entre un `w%` y un `w+1%` consumido, y el extremo más corto se
compara con el umbral.

Cada notificación indica la medición que la activó, dice si el TBW nominal está
configurado o es supuesto e incluye el desgaste SMART de la unidad cuando se notifica, justo después
del primer motivo para que se conserve cuando Windows acorta una notificación larga. Solo el desgaste SMART,
la medición propia de la unidad sobre su desgaste, lleva al consejo de planear un reemplazo. Un TBW nominal
configurado es un presupuesto de escritura y no un punto de fin de vida, así que las notificaciones basadas en el TBW aconsejan
hacer una copia de seguridad y vigilar el estado SMART. Cuando la única prueba es un TBW nominal supuesto, la
notificación sugiere establecer el TBW nominal de la unidad (o usar **Buscar TBW nominal**).

Cuando las escrituras totales ya superaron un objetivo de TBW, la notificación y el panel lo indican
("Alcanzado", o "Límite inferior alcanzado" en el caso de un intervalo) en lugar de predecir un tiempo restante. Haber
superado el límite es un hecho conocido, así que se notifica incluso antes de que haya suficiente cobertura de supervisión para una
estimación basada en el ritmo de escritura; del mismo modo, cuando no hay ningún TBW nominal configurado para la unidad, una unidad cuyo desgaste
SMART ya está en el 100 % o más activa la condición de tiempo estimado sin necesitar un
contador de escrituras totales. Alcanzar un TBW nominal no es el
fin de la vida útil; consulta el desgaste SMART para conocer la medición propia de la unidad. Una unidad totalmente supervisada que no escribió
nada recientemente no tiene ritmo de escritura que estimar, y el panel, la CLI y las notificaciones lo indican
en lugar de pedir más cobertura de supervisión. Si el TBW nominal efectivo es 0 (por ejemplo,
`defaultSsdTbw` establecido en 0 sin un valor por unidad), no se muestran los porcentajes de TBW ni el tiempo hasta el TBW,
y solo pueden activarse las condiciones basadas en SMART.

El valor de tiempo admite **días**, **meses** o **años**. Selecciona **Todos los discos** antes de
abrir la configuración para editar el perfil predeterminado. Selecciona un disco y habilita **Usar valores propios para
este disco** para definir condiciones distintas solo para esa unidad. Al quitar los valores propios, la unidad
vuelve de inmediato al perfil global.

Las estimaciones basadas en el TBW restan las escrituras totales cuando la unidad las expone y, si no, las escrituras observadas
desde que empezó la supervisión. En ese caso, las escrituras anteriores al inicio de la supervisión son desconocidas, así que el panel, el
comando `dam endurance` y la notificación indican que la estimación puede ser optimista.
Las estimaciones solo se evalúan con suficiente cobertura de supervisión. Una condición
superada crea una fila en el Centro de alertas y una notificación nativa de Windows. Ambas ofrecen las
mismas opciones para posponer: 5 minutos, 30 minutos, 1 hora, 1 día y 1 semana. Esta posposición se limita a la regla de resistencia
de ese disco; los demás discos y tipos de alertas siguen funcionando con normalidad.

---

## Búsqueda del TBW nominal {#rated-tbw-lookup}

### Configuración guiada {#guided-setup}

Si no hay ninguna clave de Serper configurada, el inicio normal de la bandeja ofrece configurar la búsqueda en línea opcional:

- **Configurar:** abre el paso de configuración de Serper.
- **Ahora no:** cierra la pregunta; vuelve a aparecer en el siguiente inicio.
- **No volver a mostrar:** desactiva la pregunta al iniciar.

Puedes volver a abrir la configuración guiada desde Configuración en cualquier momento.

### Elegir un método de análisis {#choose-an-analysis-method}

La configuración ofrece dos opciones distintas:

- **Verificación con Foundry Local:** usa un modelo en el dispositivo para extraer afirmaciones y, después, valida cada afirmación con las pruebas de origen.
- **Análisis de pruebas solo con Serper:** modo reducido que nunca instala ni inicia Foundry. Solo acepta, de forma determinista, los valores TBW vinculados explícitamente a la capacidad del modelo solicitado en los títulos y fragmentos de Serper.

Ambos modos requieren una acción explícita, **Aplicar valor** o **Aplicar intervalo**, antes de cambiar el valor nominal de la unidad. Cuando varios valores respaldados por fuentes no coinciden, aplicar el intervalo completo conserva esa incertidumbre.

### Instalar Foundry Local desde la aplicación {#install-foundry-local-in-app}

Cuando la ventana modal de búsqueda indica que falta Foundry Local, selecciona **Instalar Foundry Local**.
Entonces, la aplicación:

1. Usa el Administrador de paquetes de Windows para instalar exactamente el paquete oficial `Microsoft.FoundryLocal`
  desde el origen `winget`.
2. Verifica la instalación con `foundry --version`.
3. Busca un modelo compatible en el dispositivo.
4. Ofrece la descarga del modelo por separado cuando todavía hace falta y, después, reanuda la búsqueda.

La instalación solo empieza después de que selecciones el botón. Los contratos del paquete y del origen se aceptan
para esa instalación solicitada, y es posible que Windows solicite tu aprobación. Si `winget` no está disponible,
instala o actualiza **Instalador de aplicación** desde Microsoft Store y vuelve a intentarlo. Los requisitos previos actuales de Microsoft
para Foundry Local incluyen Windows 11, versión 24H2 o posterior, y una GPU
compatible con DirectX 12; en los sistemas no compatibles, la ventana modal muestra el error del administrador de paquetes.

### Privacidad y flujo de datos {#privacy-and-data-flow}

Una búsqueda con Foundry tiene dos fases:

1. **Búsqueda web con Serper:** envía a Serper el modelo de la unidad y los términos de búsqueda.
2. **Verificación con Foundry Local:** analiza localmente en el equipo las pruebas devueltas.

La aplicación rechaza los valores candidatos que no estén respaldados explícitamente por el texto de origen o que no coincidan con la capacidad de la unidad solicitada.

El modo solo Serper hace la misma búsqueda web, pero reemplaza la fase 2 por un análisis determinista. Se indica claramente como modo reducido y no afirma tener verificación con IA local.

### Almacenamiento de las claves de API {#api-key-storage}

Las claves de API de Google y Serper se guardan por usuario de Windows en:

`%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json`

Las claves se cifran con DPAPI de Windows con el ámbito `CurrentUser`. Una clave cifrada para una cuenta de Windows no se puede descifrar desde otra cuenta. Los campos de clave heredados en texto sin formato se migran a campos protegidos al cargarlos.

También se admiten alternativas mediante variables de entorno:

- `SERPER_API_KEY`
- `GOOGLE_API_KEY`
- `GOOGLE_CSE_ID`

Serper es el proveedor predeterminado y recomendado para los usuarios nuevos. Google Custom Search sigue disponible solo para los clientes existentes.

### Ejecutar una búsqueda {#run-a-lookup}

1. Selecciona el SSD.
2. Haz clic con el botón derecho en la etiqueta **TBW nominales/estimados**.
3. Elige **Buscar TBW nominal**.
4. Revisa las fuentes, la coincidencia entre fuentes y los valores candidatos.
5. Selecciona **Aplicar valor** para un solo valor o **Aplicar intervalo** para conservar valores respaldados que no coinciden.

No cambia nada hasta que se aplica un candidato de forma explícita.

---

## Alertas, descarte y posposición {#alerts-dismissal-and-snoozing}

### Tipos de alertas {#alert-types}

El recopilador puede generar alertas por:

- Escrituras altas del SSD en una hora.
- Escrituras altas o críticas del SSD en 24 horas.
- Escrituras altas por proceso en una hora.
- Escrituras combinadas de procesos altas.
- Resistencia restante notificada por SMART, escrituras totales que alcanzan una proporción del TBW nominal o
  tiempo estimado hasta el límite de resistencia por debajo de los umbrales configurados.
- Errores de controladora repetidos del evento 11 de Disk de Windows.

El tiempo de espera entre alertas impide que la misma regla y el mismo ámbito creen alertas continuamente.

### Centro de alertas {#alert-center}

El Centro de alertas principal muestra una fila agrupada por regla para las ocurrencias no descartadas de la última hora. Las repeticiones se resumen con un recuento.

### Descartar una alerta {#dismiss-an-alert}

Usa cualquiera de estas opciones:

- El botón **x** de una fila.
- Haz clic con el botón derecho y elige **Descartar del Centro de alertas**.

Como una fila puede representar varias ocurrencias repetidas, descartar la fila descarta todas las ocurrencias que representa. El descarte se mantiene tras los reinicios.

Descartar **no** deshabilita la regla de alerta. Una ocurrencia futura puede volver a aparecer.

### Ver o restaurar alertas descartadas {#view-or-restore-dismissed-alerts}

1. Selecciona **Todas las alertas** en la parte superior derecha del Centro de alertas.
2. Busca un registro marcado como **Descartada**.
3. Selecciona **Restaurar** para que esa ocurrencia vuelva a poder aparecer en el Centro de alertas principal (si sigue dentro de la ventana de una hora).

Los registros descartados siguen guardados hasta que la limpieza normal por retención los quita.

### Posponer frente a descartar {#snooze-versus-dismiss}

- **Descartar** oculta las ocurrencias de alertas registradas.
- **Posponer un proceso** silencia las alertas nuevas de un proceso hasta la hora elegida. Las alertas por proceso
  comprueban los tres procesos que más escribieron en la última hora y que no están pospuestos, así que un proceso pospuesto nunca
  oculta a otro proceso que supere el umbral.
- **Posponer la advertencia de resistencia** silencia solo la regla de resistencia de ese disco hasta la hora elegida.
- **Posponer todas** detiene la evaluación de todas las alertas nuevas hasta la hora elegida.

Descarta una alerta cuando ya hayas revisado la notificación. Pospón las alertas cuando esperes una carga de trabajo conocida y no quieras alertas nuevas durante un tiempo.

### Icono de la bandeja {#tray-icon}

El icono de la bandeja refleja la peor alerta no descartada de la última ventana de una hora:

- Verde: ninguna alerta de advertencia o crítica visible.
- Ámbar: advertencia.
- Rojo: crítica.

Al mantener el puntero sobre el icono se muestra cuánto se escribió hoy en una unidad. Elige esa unidad en
**Configuración -> Alertas de actividad de escritura -> Unidad que se muestra en la información sobre herramientas del icono de la bandeja**. **Automático** elige
el SSD que contiene Windows; si no lo hay, el primer SSD conectado; y si no hay ningún SSD, la unidad que
contiene Windows. Si la unidad elegida no está conectada, se usa Automático hasta que vuelva. Una
unidad que no notifica ni un número de serie ni un identificador único no se puede reconocer después de
desconectarla, así que vuelve a elegirla después de volver a conectarla. Si se restablece la base de datos de supervisión y
la unidad registrada para tu elección resulta ser otra unidad, la información sobre herramientas vuelve a
Automático.

La etiqueta SSD/HDD procede del tipo de medio que notifica Windows. Las unidades antiguas a menudo no notifican ningún tipo
de medio; en ese caso, el monitor usa la velocidad de rotación de la unidad y, después, le pregunta si tiene penalización
de búsqueda (solo la tienen los discos giratorios). Si no hay respuesta, una unidad que Windows considera giratoria a una velocidad
desconocida es un HDD y una unidad NVMe es un SSD. En los demás casos, la unidad se muestra como **medio desconocido**
en lugar de suponer que es un SSD. Un disco que proporciona un programa, como un disco RAM o un VHD montado,
se muestra como **disco virtual**. Igual que los discos duros, los discos virtuales y las unidades de medio
desconocido no reciben alertas de volumen de escritura ni de resistencia de SSD, aunque tengan guardada una
opción de alerta.

---

## Análisis SMART en vivo {#live-smart-scan}

Las alertas de errores de controladora tienen una acción contextual llamada **Ejecutar análisis SMART en vivo**.

El análisis es de solo lectura. Combina las pruebas disponibles de:

- El estado de mantenimiento, el estado operativo y los detalles operativos de `MSFT_PhysicalDisk`.
- Los contadores de errores de `MSFT_StorageReliabilityCounter` y la temperatura máxima de funcionamiento nominal de la
  unidad. Windows solo los devuelve a un proceso con privilegios elevados, así que un panel sin elevación
  los omite.
- La identidad y el estado de `Win32_DiskDrive`.
- La página de registro SMART/Health de NVMe directa `0x02` cuando está disponible.
- El recuento de errores de controladora que representa la alerta.

Los valores notificados por Windows y la telemetría SMART directa se muestran por separado, cada uno con su
origen, para que puedas ver cuándo no coinciden; un cero medido por la unidad se muestra como cero. Un valor
que ningún origen notificó se muestra como **No notificado** en lugar de suponer que es correcto, y un disco que ningún
origen puede encontrar se indica como no disponible. El estado de Windows se asocia al disco por su número
de disco local y se muestra como **No notificado** si esa asociación es ambigua. Cada consulta a Windows deja de
esperar resultados al cabo de 10 segundos.

Una advertencia crítica de NVMe se descodifica en sus marcas. Una advertencia que solo indica una temperatura
fuera del umbral de la unidad (demasiado alta o demasiado baja) se califica como atención, porque la unidad se recupera
cuando su temperatura vuelve a su intervalo nominal; cualquier otra marca se califica como crítica. Los estados
operativos de Windows como medio con errores, error de E/S, error de hardware del dispositivo y no utilizable se califican como
críticos.

Los posibles resultados son correcto, atención, crítico, limitado y no disponible.

### Limitaciones de USB, RAID y discos virtuales {#usb-raid-and-virtual-disk-limitations}

Muchos puentes USB, controladoras RAID, discos virtuales y algunos controladores de almacenamiento no transmiten los comandos SMART. **Limitado** significa que no se pudo leer la telemetría; no demuestra que el disco o la conexión estén en buen estado.

Si hay errores de controladora recurrentes:

1. Haz una copia de seguridad de los datos importantes.
2. Prueba otro cable y otro puerto.
3. Evita los concentradores sin alimentación.
4. Comprueba la alimentación y la refrigeración de la carcasa.
5. Compara el comportamiento con una conexión SATA/NVMe directa cuando sea posible.
6. Revisa los eventos System de Windows para ver si se repiten.

---

## Principales solicitudes de escritura por aplicación {#top-application-write-requests}

La tabla de procesos responde a qué software está solicitando escrituras de archivos. No asigna cada escritura física en disco a un proceso.

Las ventanas de tiempo seleccionables van desde el último minuto hasta el último año. Las entradas de `svchost` incluyen los nombres de los servicios hospedados cuando Windows los expone.

Para obtener una atribución precisa basada en ETW, ejecuta el recopilador como el servicio LocalSystem instalado o ejecuta la recopilación de desarrollo con privilegios elevados. Si ETW no se inicia, el recopilador registra una advertencia y usa los contadores acumulados de E/S de procesos de Win32, que también incluyen la E/S de canalizaciones y dispositivos y, por tanto, cuentan de más la actividad relacionada con el disco.

Si una sesión de ETW en ejecución se detiene por sí sola, el recopilador lo detecta en la siguiente muestra, registra un error
en el registro de eventos Aplicación de Windows (origen **DiskActivityMonitor.Service**), conserva la E/S ya
contada e inicia una nueva sesión de ETW. La E/S de procesos desde el momento en que se detuvo la sesión hasta que se
reemplaza no se registra; el registro y `dam status` indican ambos momentos, así que el hueco se puede identificar. Si
ETW no se puede reiniciar, o vuelve a detenerse menos de una hora después de un reinicio, el recopilador cambia a los
contadores de Win32 hasta que se reinicia el servicio y genera una alerta **El seguimiento de escrituras por proceso cambió a los contadores
de Win32**. `dam status` muestra el modo de seguimiento en uso y la última interrupción.

### Por qué se atribuye tanto a "System" {#why-so-much-is-attributed-to-system}

`System` es el propio kernel de Windows (PID 4), no una aplicación. Sus escrituras las emiten componentes
del kernel en nombre de todo el equipo:

- el **administrador de caché**, al vaciar páginas que otras aplicaciones modificaron,
- las actualizaciones de **metadatos y del diario de NTFS** (`$Mft`, `$LogFile`, `$Bitmap`, `$UsnJrnl`),
- el **administrador de memoria**, al escribir `pagefile.sys`,
- los **controladores** en modo kernel y los controladores de filtro.

Así que el nombre del proceso no puede identificar el trabajo, pero el archivo de destino sí.

### Qué archivos escribió un proceso {#which-files-a-process-wrote}

Haz clic en el pequeño icono de información de una fila de **Principales solicitudes de escritura por aplicación** para abrir el desglose
por archivo de ese proceso, o mueve el foco del teclado al icono y presiona Entrar. Mantener el puntero sobre el
icono solo muestra su información sobre herramientas. Cada archivo muestra
su proporción del tamaño, una clasificación (metadatos NTFS, archivo de paginación, subárbol del
Registro, disco virtual, índice de búsqueda, Defender, registro de eventos, instantánea, temporal, archivo de registro, base de datos,
ruta de red) y una línea que explica qué causa ese tipo de escritura. Al abrirlo para `System`
también se muestra la explicación del kernel anterior.

Los mismos datos están disponibles desde la CLI:

```powershell
dam files System --minutes 60 --count 15
```

La atribución por archivo requiere el recopilador ETW y se controla en Configuración:

| Opción | Predeterminado | Significado |
|---|---|---|
| Registrar qué archivos escribe cada proceso | activado | Interruptor principal de la atribución por archivo. |
| Archivos guardados por proceso / minuto | 15 | Archivos con más actividad que se guardan para cada proceso cada minuto. |
| Mínimo por archivo (KB/min) | 64 | Los archivos por debajo de este valor en un minuto se agrupan en la fila agregada de los demás archivos. |
| Historial de archivos (días) | 30 | Las filas por archivo son mucho más numerosas, así que caducan antes que el resumen por proceso. Configurable entre 1 y 365 días. |
| Archivos seguidos en memoria | 20000 | Límite superior de archivos distintos de los que se hace seguimiento entre muestras. |
| Filas cargadas por página | 100 | Filas proceso/archivo que se agregan cada vez en la vista de todos los discos. Configurable entre 25 y 1000. |

Debido al tamaño mínimo, los archivos de la lista suelen representar la mayoría (no la totalidad) de las escrituras
lógicas de un proceso; la ventana modal indica la proporción exacta.

### Actividad de archivos en los discos {#file-activity-across-disks}

Selecciona **Todos los archivos** junto a **Principales solicitudes de escritura por aplicación** para abrir la misma vista de análisis de archivos
para todos los discos supervisados. Todos los discos se seleccionan cada vez que se abre la vista. Usa las casillas
de los discos para quedarte con un disco o con cualquier combinación de discos, y usa **Seleccionar todo** para restaurar la
vista completa. Las rutas de archivo se registran por letra de unidad, así que cada letra se ofrece bajo la unidad
que la tiene ahora; una unidad que ya no está conectada solo aparece cuando ninguna unidad conectada usa
sus letras.

Las filas de archivos, el gráfico de anillo de proporción por proceso, la escala temporal de escrituras, el resumen por tipo de archivo, los totales y el texto de cobertura
se actualizan a partir de la misma selección de discos. Las filas agregadas incluyen el nombre del proceso y el volumen del disco para que
el proceso que escribe y el destino sigan visibles. El disco de cada ruta se deduce de rutas normalizadas
con letra de unidad; las rutas de red, las rutas sin montar y los registros agregados que no se pueden asignar a un disco
físico no se incluyen en esta vista.

Al principio, la vista solo consulta y muestra el número configurado en **Filas cargadas por página**. Selecciona
**Mostrar más** para agregar la siguiente página de la clasificación sin volver a crear las filas que ya están en pantalla. El
pie indica cuántas filas hay cargadas y si hay más disponibles. Cambiar el filtro de discos
o el intervalo de tiempo devuelve la lista a su primera página. Los totales por proceso y la escala temporal siguen agregados
sobre toda la ventana de tiempo seleccionada; el resumen por tipo de archivo describe las filas cargadas hasta el momento.

### Análisis en el desglose por archivo {#analytics-in-the-per-file-breakdown}

El botón **Análisis** del encabezado del desglose muestra u oculta una franja de gráficos sobre la lista de archivos:

- **Proporción de escrituras por proceso**: un gráfico de anillo que muestra todos los procesos que escribieron durante la ventana
  de tiempo seleccionada, con el proceso que abriste separado y resaltado. El centro muestra el total, así que
  ves de inmediato si este proceso es el que más escribe o uno secundario.
- **Volumen de escritura a lo largo del tiempo**: las escrituras del propio proceso agrupadas a lo largo de la ventana de tiempo (como máximo 48
  intervalos). Una sola barra alta es una ráfaga; una fila uniforme es una escritura continua en segundo plano. El
  intervalo con más actividad aparece resaltado.
- **Bytes escritos por tipo de archivo**: los archivos seguidos agrupados por extensión. Responde a la pregunta "¿son
  registros, bases de datos o archivos temporales?" sin leer cada ruta.

### Acciones de las filas {#row-actions}

Cada fila de archivo tiene cuatro acciones a la derecha y el mismo comando de copia en su menú contextual:

| Icono | Acción | Notas |
|---|---|---|
| Copiar | Copiar ruta completa | Copia la ruta exacta al Portapapeles. También está disponible como **Copiar ruta completa** al hacer clic con el botón derecho. |
| Ojo | Seguimiento en vivo | Muestra las líneas nuevas a medida que se escriben. Deshabilitado para las extensiones binarias. |
| Carpeta | Abrir la carpeta contenedora | Abre el Explorador de archivos con el archivo seleccionado. Deshabilitado para las rutas a las que el Explorador no puede acceder. |
| Candado | Buscar identificadores abiertos | Enumera los procesos que tienen abierto ese archivo en este momento. |
| Papelera | Eliminar | Pide confirmación y, después, indica exactamente por qué falló una eliminación. |

El **seguimiento en vivo** abre el archivo con acceso compartido de lectura/escritura/eliminación, así que nunca bloquea el proceso
que está escribiendo. Llena la vista con las últimas líneas y, después, sondea el archivo una vez por segundo. *Seguir* mantiene
la línea más reciente a la vista y *Pausar* congela la presentación sin detener al proceso que escribe. Si el archivo
se trunca o se rota, la vista vuelve a empezar y lo indica. Los archivos cuya extensión está en la lista de
binarios no se abren como texto; el visor explica el motivo.

La seguridad del seguimiento se basa en un trabajo acotado, no en el tamaño total del archivo. El lector salta directamente al final y
solo descodifica la ventana final configurada, así que un registro de varios gigabytes no requiere leer el
archivo entero. Las pruebas controladas con archivos dispersos de 1 MiB a 8 GiB mostraron un tiempo de lectura prácticamente constante
con una ventana de 512 KiB (de 1 a 5 ms aproximadamente tras el calentamiento, unos 3 MiB de asignación administrada temporal).
Una ventana de 4 MiB asignaba unos 24 MiB por lectura, así que 512 KiB sigue siendo el valor predeterminado conservador. La
presentación tiene un límite independiente de 1 MiB de texto descodificado para los archivos minificados con líneas extremadamente largas.

**Eliminar** nunca usa la Papelera de reciclaje. Cuando falla, el motivo se clasifica en lugar de mostrarse
como un error sin procesar:

| Resultado | Significado |
|---|---|
| Solo lectura | El archivo tiene el atributo de solo lectura. Quítalo y vuelve a intentarlo. |
| Acceso denegado | Problema de permisos, de propiedad o de elevación. |
| En uso por otro proceso | Otro proceso tiene un identificador que entra en conflicto. |

En los dos últimos casos, el botón **Buscar qué lo bloquea** ejecuta Sysinternals Handle e indica los
procesos que lo tienen abierto con sus PID. Sin derechos de administrador, los identificadores de otras cuentas
no son visibles, y la aplicación lo indica en lugar de informar de un "no se encontró nada" engañoso.

### Sysinternals Handle {#sysinternals-handle}

**Rastrear identificadores abiertos**, en el pie del desglose, enumera todos los archivos, claves y objetos que el proceso
tiene abiertos en este momento. Tanto esta acción como la búsqueda de bloqueos por archivo necesitan `handle.exe`, que la aplicación busca
en este orden:

1. Junto a la base de datos de supervisión, en `%ProgramData%\DiskActivityMonitor`.
2. En cualquier directorio de `PATH`.

Si no está, la aplicación explica qué es y ofrece descargarlo. La descarga procede
solo del punto de conexión HTTPS oficial de Sysinternals
(`https://download.sysinternals.com/files/Handle.zip`); las redirecciones a cualquier otro host se rechazan,
solo se extraen los ejecutables de Handle y el CLUF, y el resultado se guarda junto a la base de datos.
No se instala nada en todo el sistema y no se requiere elevación.

Handle solo enumera los identificadores de otros usuarios cuando el propio Disk Activity Monitor se ejecuta
con privilegios elevados. Cada rastreo indica si se ejecutó con privilegios elevados, para que un resultado vacío nunca se malinterprete.

### Configuración del seguimiento en vivo {#live-tail-settings}

| Opción | Predeterminado | Significado |
|---|---|---|
| Extensiones de archivo binario | Los valores predeterminados de Yagu para binarios, multimedia, archivos comprimidos y bases de datos | Extensiones que el icono del ojo nunca abre como texto. Separadas por punto y coma. |
| Líneas mostradas al abrir | 200 | Últimas líneas que se cargan al abrir el seguimiento. |
| Máximo de líneas en búfer | 5000 | Límite de líneas conservadas, para que un registro con mucha actividad no crezca sin límite. |
| Máximo descodificado por sondeo (KiB) | 512 | Limita cada lectura, sea cual sea el tamaño total del archivo o de la ráfaga de datos agregados. |
| Máximo de texto mostrado (KiB) | 1024 | Limita el texto descodificado conservado aunque las líneas sean extremadamente largas. |

**Restaurar extensiones predeterminadas** vuelve a poner la lista incluida. Vaciar el cuadro por completo conserva la
lista anterior en lugar de permitir el seguimiento de todos los archivos.

### Tamaño de la base de datos y compactación {#database-size-and-compaction}

Disk Activity Monitor vigila su propia base de datos y avisa cuando supera un umbral.

| Opción | Predeterminado | Significado |
|---|---|---|
| Avisar por encima de (GB) | 1 | Total de la base de datos, su registro de escritura anticipada y su índice. Establece 0 para deshabilitarlo. |
| Repetir la advertencia después de (horas) | 12 | Intervalo mínimo entre advertencias repetidas. |

La advertencia ofrece **Compactar ahora**, que crea un punto de control del registro de escritura anticipada y ejecuta un `VACUUM`
de SQLite. Eliminar el historial caducado solo marca las páginas como reutilizables, así que una base de datos que ha eliminado muchos
datos sigue ocupando mucho en el disco hasta que se reconstruye; la compactación devuelve ese espacio. No se pierde
historial, pero la reconstrucción bloquea brevemente el recopilador y puede tardar minutos en un archivo grande.

Si el panel está minimizado, en la bandeja o sin el foco cuando se supera el umbral, la
advertencia también llega como notificación de Windows con un botón **Compactar ahora**. La compactación siempre
se ejecuta en el panel y no en el proceso de corta duración de la notificación. También puedes compactar en
cualquier momento desde **Configuración -> Tamaño de la base de datos -> Compactar la base de datos ahora**.

---

## Reglas de suspensión automática {#auto-suspend-rules}

La suspensión automática congela todos los subprocesos de los procesos coincidentes cuando sus solicitudes de escritura lógica en una hora móvil superan un umbral.

### Crear una regla {#create-a-rule}

1. Abre Configuración.
2. Elige un proceso que el recopilador ya haya detectado para una regla por nombre, o busca un
  ejecutable para vincular la regla a esa ruta exacta.
3. Establece el umbral en GB/hora.
4. Elige el comportamiento:
   - **Confirmar:** pregunta mediante una notificación del sistema antes de suspender.
  - **Automático:** suspende de inmediato un proceso con una regla de ruta exacta y avisa después. Las reglas por nombre
    solo funcionan con confirmación.
5. Guarda las reglas.

### Suspender desde una alerta {#suspend-from-an-alert}

Una alerta sobre un único proceso que escribe mucho ofrece un botón **Suspender `<process>`** y un
selector **Suspender durante**: 5 minutos, 15 minutos, 30 minutos, 1 hora o hasta que lo reanudes.
El valor preseleccionado procede de **Suspender durante (minutos)** en Configuración y, de forma predeterminada, es de 30
minutos; establécelo en `0` para que las suspensiones duren hasta que las reanudes. La notificación de confirmación
que genera una regla de suspensión automática ofrece el mismo selector.

Cuando transcurre el intervalo elegido, la aplicación reanuda el proceso automáticamente y publica una
notificación. Las suspensiones elegidas como "Hasta que lo reanude" nunca se liberan automáticamente. Si una
instancia no se puede reanudar (por ejemplo, porque se deniega el acceso), sigue en la lista, la notificación
lo indica y la aplicación lo vuelve a intentar cada 5 minutos; las instancias que se reanudaron o que terminaron
salen de la lista.

Suspender un proceso que ya está suspendido, por ejemplo desde una notificación antigua, no
lo suspende por segunda vez: Windows cuenta las suspensiones anidadas, y una sola reanudación dejaría
el proceso congelado. Las instancias nuevas del mismo programa se agregan a la entrada existente, y la
entrada conserva la hora de reanudación más tardía entre la actual y la recién elegida ("Hasta que lo reanude" es la
más tardía). Una regla de suspensión automática nunca cambia una entrada que ya existe. Un proceso suspendido por
otra herramienta se deja como está y no se incluye en la lista, así que la aplicación nunca reanuda una suspensión que no
hizo ella.

### Reanudar un proceso {#resume-a-process}

La tarjeta **Procesos suspendidos** del panel enumera todos los procesos que esta aplicación suspendió, ya sea por una
regla de suspensión automática o porque los suspendiste tú. Cada fila muestra el origen, cuándo se suspendió y
si se reanuda según una programación o espera a que lo hagas tú, con un botón **Reanudar**; **Reanudar todo**
los libera a la vez. La misma lista aparece en Suspendidos actualmente, en Configuración, y las
notificaciones de suspensión incluyen una acción **Reanudar**.

### Notas de seguridad {#safety-notes}

- Las reglas creadas a partir de la lista de procesos detectados coinciden con el nombre de la imagen ejecutable y pueden afectar a
  varios procesos con ese nombre. Las reglas creadas con Examinar solo coinciden con la ruta del ejecutable seleccionado.
- Las acciones de reanudación validan el id. de proceso registrado, la hora de creación y la ruta del ejecutable para que no se reanude por error un
  id. de proceso reciclado ni un ejecutable con el mismo nombre. Un proceso registrado
  solo sale de la lista cuando se reanudó o cuando se comprobó que terminó; uno que no se puede comprobar
  ni reanudar sigue en la lista.
- Si a un registro de suspensión antiguo o dañado le faltan las identidades exactas, la reanudación falla de forma segura y conserva
  el registro en lugar de seleccionar un proceso por nombre.
- Si la aplicación suspende un proceso pero no puede guardarlo en su base de datos, vuelve a reanudar el proceso
  y lo indica en una notificación. Una regla de suspensión automática cuyo intento falló de esta forma o fue rechazado (por ejemplo, por acceso denegado) espera 5 minutos antes de volver a intentarlo con ese proceso. Si tampoco puede reanudarlo, la notificación indica el
  id. del proceso; reanúdalo en el Monitor de recursos (clic con el botón derecho > Reanudar proceso) o reinícialo.
- Suspender procesos del sistema, de seguridad, de almacenamiento o del shell puede desestabilizar Windows o interrumpir operaciones con datos.
- La bandeja puede controlar los procesos normales del usuario actual. Los procesos con privilegios elevados o de otros usuarios pueden requerir una instancia de la bandeja con privilegios elevados.
- Usa el modo Confirmar hasta que hayas validado una regla.

---

## Idioma {#language}

Disk Activity Monitor está disponible en inglés, chino (simplificado), hindi, español, árabe, francés, bengalí, portugués, ruso e indonesio, los diez idiomas más hablados por número total de hablantes. El panel, el menú de la bandeja, las notificaciones, las alertas, la línea de comandos `dam`, el instalador y esta guía están traducidos. Las traducciones se hicieron con ayuda automática; informa de los problemas de redacción como incidencias de GitHub.

- **Predeterminado:** la aplicación sigue el idioma para mostrar de Windows. Si Windows usa un idioma que no está en la lista, la aplicación usa el inglés. Las variantes regionales se asignan a su idioma, así que francés (Canadá) usa el francés y portugués (Portugal) usa el portugués.
- **Elegir un idioma:** abre **Configuración -> Idioma** y elige uno. El cambio se aplica de inmediato al panel abierto, al menú de la bandeja y a las notificaciones posteriores, y se guarda para tu cuenta de Windows. Elige **Idioma para mostrar de Windows** para volver a seguir a Windows.
- **De derecha a izquierda:** en árabe, el diseño del panel se refleja. Los gráficos mantienen un eje de tiempo de izquierda a derecha, y las rutas de archivo siguen de izquierda a derecha.
- **Alertas:** el servicio recopilador escribe el texto de cada alerta cuando la genera. Las alertas generadas después de cambiar el idioma usan el idioma nuevo; las alertas ya registradas conservan el idioma en el que se escribieron. Si hay varios usuarios de Windows, el servicio usa el idioma del usuario cuyo panel se inició o cambió de idioma más recientemente.
- **Línea de comandos:** `dam` usa el idioma que guardaste o, si no elegiste ninguno, el de Windows. Establece la variable de entorno `DAM_LANGUAGE` en un código de idioma (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`) para invalidarlo en un shell, por ejemplo `$env:DAM_LANGUAGE = 'en'`. Los nombres de los comandos, las opciones y la salida JSON nunca se traducen.
- **Instalador:** el programa de instalación elige automáticamente el idioma para mostrar de Windows y solo pregunta cuando no encuentra una coincidencia.
- **Los números y las fechas** siguen la configuración regional de Windows en todos los idiomas.

---

## Referencia de la configuración {#settings-reference}

La configuración del recopilador para todo el equipo se guarda en `%ProgramData%\DiskActivityMonitor\config.json`. El servicio vigila este archivo y vuelve a cargar los cambios válidos. Los archivos mal formados y los mayores de 1 MiB se ignoran, y se conserva la última configuración válida conocida.

| Opción | Predeterminado | Significado |
|---|---:|---|
| `sampleIntervalSeconds` | `5` | Intervalo de muestreo del disco físico. |
| `dashboardRefreshSeconds` | `15` | Intervalo de actualización del panel. |
| `retentionDays` | `365` | Antigüedad a partir de la cual se eliminan las muestras por minuto y el historial de alertas. |
| `processMinMbPerMinute` | `0.5` | Mínimo de ruido por proceso, en MB decimales por minuto. |
| `ssdWarnGbPerHour` | `10` | Umbral de advertencia del SSD en una hora, en GB decimales. |
| `ssdWarnGbPerDay` | `100` | Umbral de advertencia del SSD en 24 horas, en GB decimales. |
| `ssdCriticalGbPerDay` | `250` | Umbral crítico del SSD en 24 horas, en GB decimales. |
| `processWarnGbPerHour` | `5` | Umbral de escritura lógica de un solo proceso, en GB decimales. |
| `allProcessesWarnGbPerHour` | `20` | Umbral de escritura lógica combinada, en GB decimales. |
| `alertCooldownMinutes` | `5` | Intervalo mínimo de repetición para una regla/ámbito. |
| `enableControllerErrorAlerts` | `true` | Supervisar el proveedor `disk`, evento 11, del registro System. |
| `controllerErrorWindowDays` | `14` | Ventana de agregación del evento 11. |
| `controllerErrorWarnCount` | `3` | Recuento de advertencia de la controladora. |
| `controllerErrorCriticalCount` | `10` | Recuento crítico de la controladora. |
| `defaultSsdTbw` | `150` | Límite inferior de la estimación que se usa cuando el TBW es desconocido. |
| `defaultSsdTbwUpper` | `600` | Límite superior de la estimación que se usa cuando el TBW es desconocido. |
| `diskTbwRatings` | vacío | Valores TBW inferiores/exactos por disco. |
| `diskTbwRatingsUpper` | vacío | Valores TBW superiores por disco. |
| `defaultEnduranceAlert` | 1 año / 20 % / 80 % | Perfil global: tiempo estimado hasta el límite de resistencia, resistencia restante notificada por SMART y escrituras totales como proporción del TBW nominal (`enableTbwConsumed`, `tbwConsumedPercent`). |
| `diskEnduranceAlertOverrides` | vacío | Perfiles completos por disco que reemplazan las condiciones de resistencia globales. |
| `diskMonitoring` | vacío | Qué unidades se supervisan: `true` o `false` por id. de unidad. En las demás decide su tipo. Consulta [Unidades supervisadas](#monitored-drives). |
| `diskIdentities` | vacío | Se escribe cuando se guarda una opción por unidad o la unidad de la información sobre herramientas de la bandeja: a qué unidad física pertenece cada id. de disco, para que una base de datos de supervisión nueva dé a esa unidad el mismo id. Los campos que falten en un guardado posterior se conservan del registro anterior. |
| `highCoveragePercent` | `90` | Cobertura de supervisión mínima necesaria para las afirmaciones de ritmo por calendario y de estimación de resistencia. |
| `enduranceCoverageWindowDays` | `7` | Ventana móvil del historial que se usa para validar las estimaciones de resistencia (1-365 días). |
| `trackFileTargets` | `true` | Interruptor principal de la atribución por archivo. |
| `fileTargetsPerProcessPerMinute` | `15` | Archivos con más actividad que se guardan por proceso y por minuto. |
| `fileTargetMinKbPerMinute` | `64` | Tamaño mínimo por archivo, en KB decimales, para que se guarde un minuto. |
| `fileTargetRetentionDays` | `30` | Antigüedad a partir de la cual se eliminan las filas por archivo (1-365). |
| `fileTargetTrackingLimit` | `20000` | Archivos distintos de los que se hace seguimiento en memoria entre muestras. |
| `fileTargetPageSize` | `100` | Filas que se agregan por página en la actividad de archivos de todos los discos (25-1000). |
| `databaseSizeWarnGb` | `1` | Avisar cuando la base de datos, el WAL y el índice juntos superen este número de GB decimales. `0` lo deshabilita. |
| `databaseSizeAlertCooldownHours` | `12` | Intervalo mínimo entre advertencias repetidas de tamaño de la base de datos. |
| `alertLanguage` | Windows | Código del idioma en el que el recopilador escribe el texto de las alertas nuevas. El panel lo establece en el idioma que eligió su usuario; vacío significa el idioma para mostrar de Windows de la cuenta del servicio. |
| `binaryExtensions` | ver más abajo | Extensiones que el seguimiento en vivo nunca abre como texto. |
| `tailInitialLines` | `200` | Últimas líneas que se cargan al abrir un seguimiento en vivo. |
| `tailMaxLines` | `5000` | Número máximo de líneas que conserva el seguimiento en vivo. |
| `tailMaxReadKb` | `512` | Máximo de KiB descodificados en una lectura inicial o incremental del seguimiento. |
| `tailMaxBufferKb` | `1024` | Máximo aproximado de KiB de texto UTF-16 descodificado que conserva el visor. |
| `liveGraphRetentionMinutes` | `15` | Muestras detalladas del disco físico que se conservan para el gráfico en vivo (1-120). |

`binaryExtensions` es una lista separada por punto y coma que se inicializa con las extensiones predeterminadas de binarios, omitidos y archivos comprimidos
de Yagu, así que los ejecutables, los archivos multimedia, las fuentes, los documentos, las bases de datos, los volcados y los archivos comprimidos quedan
excluidos del seguimiento en vivo. Edítala en **Configuración -> Seguimiento de archivos en vivo**, donde **Restaurar extensiones
predeterminadas** devuelve la lista incluida.

Es preferible usar el panel o la CLI en lugar de editar a mano. Si editas el JSON a mano, mantén una sintaxis JSON válida y conserva los tipos numéricos y booleanos.

El comportamiento de la sesión y las preferencias de uso de la red se guardan por usuario de Windows en `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json`.

| Opción | Predeterminado | Significado |
|---|---:|---|
| `enableNotifications` | `true` | Mostrar notificaciones de escritorio de las alertas para este usuario. |
| `enableTbwWebLookup` | `true` | Habilitar la búsqueda web del TBW nominal para este usuario. |
| `suppressTbwOnlineSetupPrompt` | `false` | Desactivar la pregunta de configuración guiada de la búsqueda al iniciar para este usuario. |
| `webSearchProvider` | `serper` | Servicio de búsqueda `serper` o `google` de este usuario. |
| `tbwLookupMethod` | `FoundryLocal` | Verificación con `FoundryLocal` o análisis reducido `SerperOnly`. |
| `tbwLookupModel` | automático | Modelo de Foundry Local opcional por usuario. |
| `autoSuspendRules` | vacío | Reglas que pueden suspender procesos en la sesión de este usuario. |
| `chartColors` | vacío | Colores personalizados por gráfico y por disco/métrica, como `#RRGGBB`. |
| `collapsedPanels` | vacío | Id. de los paneles del panel o de la configuración que este usuario contrajo. |
| `trayDiskId` | automático | Unidad cuyas escrituras de hoy muestra la información sobre herramientas de la bandeja; vacío significa el SSD que contiene Windows. |
| `trayDiskIdentity` | vacío | Número de serie, id. único, tamaño y modelo de esa unidad cuando se eligió; la elección se ignora si la unidad registrada ahora con `trayDiskId` la contradice. |
| `language` | Windows | Código de idioma del panel y de la CLI de este usuario (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`); vacío sigue el idioma para mostrar de Windows. |

En el primer inicio después de actualizar desde una versión con configuración para todo el equipo, las preferencias de notificaciones y de búsqueda en línea se copian al archivo del usuario actual. Las reglas de suspensión automática heredadas no se importan; vuelve a crearlas a propósito en el panel de cada usuario.

---

## Guía de la línea de comandos {#command-line-guide}

Durante el desarrollo, usa el script auxiliar del repositorio:

```powershell
.\dam.ps1 <command> [options]
```

Las compilaciones instaladas o publicadas pueden llamar directamente a `dam.exe`.

### Estado e inventario {#status-and-inventory}

```powershell
.\dam.ps1 status
.\dam.ps1 disks
.\dam.ps1 summary --all
.\dam.ps1 summary --disk 0
.\dam.ps1 disks exclude 1
.\dam.ps1 disks include 1
```

`--disk` toma la columna **Id.** de `dam disks`. Ese id. se mantiene con la unidad física, así que después de
agregar, quitar o renumerar unidades puede ser distinto del número de disco actual de la unidad en
Windows. Las unidades que ya no están conectadas aparecen como **no conectado**.

`dam disks include` [supervisa](#monitored-drives) las unidades con los id. indicados, por ejemplo un disco
duro, y `dam disks exclude` deja de supervisarlas. Una unidad que queda fuera aparece como **no supervisado**.

`dam status` también muestra **Seguim. procesos**: si el recopilador atribuye la E/S a los procesos con
ETW o con los contadores de Win32 de reserva, y desde cuándo. Si la sesión de ETW se detuvo por sí sola,
**Últ. interrupción** indica el motivo y si ETW se reinició o el recopilador cambió a los contadores
de reserva.

### Actividad de procesos {#process-activity}

```powershell
.\dam.ps1 top --minutes 60 --count 15
.\dam.ps1 process Code
.\dam.ps1 trends --range hour --count 24 --disk 0
```

Pon entre comillas los nombres de procesos que contengan espacios.

### Resistencia {#endurance}

```powershell
.\dam.ps1 endurance --all
.\dam.ps1 endurance --disk 0
```

### Alertas {#alerts}

```powershell
# Outstanding/non-dismissed alerts
.\dam.ps1 alerts

# Include acknowledged/dismissed alerts
.\dam.ps1 alerts --all --count 100 --full

# Acknowledge/dismiss selected records
.\dam.ps1 ack 120 121

# Acknowledge all records
.\dam.ps1 ack --all
```

La CLI conserva el término histórico **acknowledge** (`ack`, que en la salida aparece como "leída") para el estado de la base de datos que usa el descarte del panel.

### Posponer {#snooze}

```powershell
.\dam.ps1 snooze list
.\dam.ps1 snooze process Code 1h
.\dam.ps1 snooze all 30m
.\dam.ps1 snooze clear Code
.\dam.ps1 snooze clear --global
.\dam.ps1 snooze clear --all
```

Ejemplos de duración: `30m`, `1h`, `1d`, `1w`.

### Configuración {#configuration}

```powershell
.\dam.ps1 config get
.\dam.ps1 config get ssdWarnGbPerHour
.\dam.ps1 config set ssdWarnGbPerHour 20
```

Cambia las preferencias de notificaciones, de búsqueda en línea y de suspensión automática en el panel; no son opciones de la CLI para todo el equipo.

### Panel en vivo en el terminal {#live-terminal-dashboard}

```powershell
.\dam.ps1 watch --interval 5
```

Presiona `Ctrl+C` para dejar de supervisar.

---

## Archivos, privacidad y copia de seguridad {#files-privacy-and-backup}

### Archivos de todo el equipo {#machine-wide-files}

`%ProgramData%\DiskActivityMonitor\`

| Archivo | Finalidad |
|---|---|
| `diskactivity.db` | Base de datos SQLite que contiene los discos, los agregados por minuto, las alertas, las posposiciones y el estado de los procesos suspendidos. |
| `diskactivity.db-wal` / `diskactivity.db-shm` | Archivos auxiliares del WAL de SQLite que pueden existir mientras hay procesos activos. |
| `config.json` | Configuración de todo el equipo. |
| `toast-error.log` | Errores de la bandeja y de las notificaciones registrados en la medida de lo posible; solo se crea cuando hace falta. |
| `logs\` | Directorio reservado para los registros de la aplicación. |

### Archivos por usuario {#per-user-files}

| Archivo | Finalidad |
|---|---|
| `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json` | Preferencias por usuario de notificaciones, búsqueda y suspensión automática. |
| `%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json` | Valores de las claves de API protegidos con DPAPI y el identificador no secreto de Google CSE. |

El instalador fija los binarios del servicio en el directorio de Program Files esperado. Abre los directorios con identificadores que no siguen vínculos, rechaza los puntos de reanálisis según los metadatos del identificador, mantiene la identidad del directorio mientras aplica la propiedad y las ACL protegidas, y concede a los usuarios estándar acceso de lectura/ejecución solo al código del servicio. La instalación y la desinstalación solo detienen el ejecutable de la bandeja en esa ruta exacta. Las solicitudes a Foundry Local solo aceptan puntos de conexión de bucle invertido y no siguen redirecciones HTTP ni usan un proxy del sistema. Las solicitudes de búsqueda con credenciales también rechazan las redirecciones para que los encabezados con las claves de API no pasen a otros orígenes. La base de datos compartida de `%ProgramData%` y la configuración del equipo siguen admitiendo escrituras de la bandeja y de la CLI, y no son una barrera a prueba de manipulaciones entre cuentas locales que no confían entre sí: otro usuario local puede alterar la telemetría o denegar el servicio, pero no puede modificar el código protegido del servicio ni leer los secretos DPAPI de otro usuario. Por eso, las preferencias de control de procesos y de uso de la red sensibles para la seguridad solo se guardan en el archivo por usuario.

### Copia de seguridad {#backup}

Para obtener una copia coherente de la base de datos:

1. Detén el servicio `DiskActivityMonitor`.
2. Sal de la aplicación de la bandeja.
3. Copia todo el directorio `%ProgramData%\DiskActivityMonitor`.
4. Vuelve a iniciar el servicio y la bandeja.

Haz también una copia de seguridad de los archivos de configuración y de secretos por usuario si esas preferencias deben acompañar a la misma cuenta de Windows. Por lo general, las claves protegidas con DPAPI no se pueden trasladar a otra cuenta de Windows; en ese caso, vuelve a escribirlas allí.

---

## Solución de problemas {#troubleshooting}

### El panel indica que no se detectaron discos {#dashboard-says-no-disks-are-detected}

- Confirma que el servicio está en ejecución:

  ```powershell
  Get-Service DiskActivityMonitor
  ```

- Abre `%ProgramData%\DiskActivityMonitor` y confirma que existe `diskactivity.db`.
- Espera al menos un intervalo de muestreo.
- Reinicia el servicio si se agregó o quitó hardware de almacenamiento y no aparece después de volver a examinar.

### Los gráficos están vacíos {#charts-are-empty}

Los intervalos de un minuto necesitan tiempo para acumularse. Espera varios minutos, selecciona el disco esperado y usa Actualizar. Comprueba el estado del servicio con `dam status`.

### La cobertura de una unidad es baja mientras el servicio está en ejecución {#one-drives-coverage-is-low-while-the-service-is-running}

El servicio no pudo leer los contadores de rendimiento `PhysicalDisk` de esa unidad durante parte del
período, así que esos minutos se excluyen de la cobertura y del ritmo de escritura de la unidad. Busca en el registro de eventos
Aplicación de Windows una advertencia del origen **DiskActivityMonitor.Service** que indique la
unidad y el error del contador. Si los contadores siguen dañados, volver a generarlos (`lodctr /R` desde un
símbolo del sistema con privilegios elevados) y reiniciar el servicio puede restaurar las lecturas.

### Los totales por proceso faltan o son inesperadamente altos {#process-totals-are-absent-or-unexpectedly-high}

- Instala o ejecuta el recopilador como servicio de Windows para tener acceso con privilegios elevados a ETW.
- Cuando ETW no está disponible, los contadores de reserva incluyen identificadores que no son de archivos, como canalizaciones y dispositivos.
- Ejecuta `dam status` y comprueba **Seguim. procesos**: si indica los contadores de Win32 después de una alerta
  **El seguimiento de escrituras por proceso cambió a los contadores de Win32**, reinicia el servicio para volver a ETW.
- Los totales por proceso son solicitudes lógicas, no escrituras físicas en disco.

### Los datos SMART no están disponibles {#smart-data-is-unavailable}

- Asegúrate de que el servicio se ejecuta con privilegios elevados o como LocalSystem.
- Las capas USB, RAID, Espacios de almacenamiento y de discos virtuales pueden ocultar los datos SMART.
- Prueba una conexión de almacenamiento directa si es posible.
- Trata Limitado/No disponible como una falta de pruebas, no como un resultado correcto.

### La alerta de errores de controladora indica un volumen equivocado {#controller-error-alert-names-the-wrong-volume}

Los registros del evento 11 de Windows identifican `HarddiskN`. Los números de los discos extraíbles o USB pueden cambiar al volver a conectarlos. La alerta conserva la ruta de dispositivo original del evento, pero muestra la asignación de volumen **actual**, y **Ejecutar análisis SMART en vivo** analiza la unidad que está conectada ahora con ese número. Comprueba el número de disco y las marcas de tiempo de los eventos antes de actuar.

### La búsqueda en línea del TBW no se puede ejecutar {#online-tbw-lookup-cannot-run}

Comprueba lo siguiente:

1. **Buscar en la web el TBW nominal de cada SSD al iniciar** está seleccionado en la configuración del panel de este usuario.
2. El proveedor seleccionado es **serper** en las configuraciones nuevas.
3. Hay una clave de Serper guardada en la configuración guiada o `SERPER_API_KEY` está establecida.
4. Para la **Verificación con Foundry Local**, Foundry Local y un modelo adecuado están instalados. Si falta
  Foundry, usa **Instalar Foundry Local** en la ventana modal de búsqueda; requiere el Administrador de paquetes de Windows (`winget`).
5. Para el **Análisis de pruebas solo con Serper**, el servicio de búsqueda está fijado en Serper; no se requieren Foundry ni un modelo local.
6. El acceso a Internet permite la API de búsqueda seleccionada.

Si no se encuentra ningún resultado verificado, no supongas el valor del modelo más parecido. Escribe manualmente el valor del fabricante cuando lo conozcas.

### Las notificaciones no aparecen {#notifications-do-not-appear}

- Confirma que las notificaciones están habilitadas en la configuración del panel de este usuario.
- Revisa la configuración de notificaciones de Windows y el Asistente de concentración o No molestar.
- Confirma que la aplicación de la bandeja está en ejecución.
- Revisa `%ProgramData%\DiskActivityMonitor\toast-error.log` si existe.

### La suspensión automática indica acceso denegado {#auto-suspend-reports-access-denied}

Probablemente el destino se ejecuta con privilegios elevados o con otra cuenta. Ejecuta la bandeja con privilegios elevados solo si necesitas controlar procesos y entiendes el impacto en la seguridad.

### La base de datos está ocupada o el WAL es grande {#database-is-busy-or-wal-is-large}

El modo WAL de SQLite permite que el servicio y la bandeja compartan datos. El recopilador crea puntos de control periódicamente y al apagarse. Cierra los lectores y reinicia el servicio para permitir un punto de control limpio. No elimines solo el WAL mientras haya procesos usando la base de datos.

### Diagnóstico del servicio {#service-diagnostics}

Comprobaciones útiles:

```powershell
Get-Service DiskActivityMonitor
sc.exe query DiskActivityMonitor
.\dam.ps1 status
Get-WinEvent -LogName System -MaxEvents 100 |
  Where-Object ProviderName -eq 'disk'
```

Cuando se ejecuta de forma interactiva, el recopilador escribe registros estructurados en su consola. Como servicio de Windows, los mensajes de hospedaje y de ciclo de vida también se pueden revisar en el Visor de eventos de Windows cuando estén disponibles.

---

## Desinstalar y restablecer {#uninstall-and-reset}

### Desinstalador incluido {#packaged-uninstaller}

El desinstalador incluido pregunta si quieres conservar la configuración para una futura reinstalación. Si eliges no
conservarla, se quitan el `config.json` del equipo y el `user-settings.json` de la cuenta de Windows que lo ejecuta;
el historial de supervisión y las claves de API protegidas con DPAPI se conservan. Un instalador posterior detecta la configuración
conservada del equipo o de la cuenta actual y pregunta si quieres reutilizarla. Los valores existentes se
conservan, mientras que las opciones introducidas por la versión más reciente reciben sus valores predeterminados actuales.

### Desinstalación mediante script {#scripted-uninstall}

Ejecuta con privilegios elevados:

```powershell
.\scripts\uninstall.ps1
```

El script quita el servicio y el acceso directo de inicio, y detiene la bandeja. Deja intencionadamente el historial de supervisión y la configuración.

### Quitar todos los datos {#remove-all-data}

Después de desinstalar y confirmar que los procesos del servicio y de la bandeja están detenidos, elimina:

- `%ProgramData%\DiskActivityMonitor`
- `%LOCALAPPDATA%\DiskActivityMonitor` de cada usuario cuyos secretos de búsqueda deban quitarse

Eliminar el directorio de datos quita de forma permanente el historial, las alertas, las posposiciones, la configuración y el estado de suspensión guardado.

---

## Flujos de trabajo de desarrollo y publicación {#developer-and-release-workflows}

### Compilar y probar {#build-and-test}

```powershell
dotnet build .\DiskActivityMonitor.slnx -c Release
dotnet test .\tests\DiskActivityMonitor.Tests\DiskActivityMonitor.Tests.csproj -c Release
```

### Compilar los instaladores {#build-installers}

Compila x64 y x86 con una sola versión y un resumen consolidado:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0
```

Cada ejecución que no es una vista previa compila primero la solución completa y, después, ejecuta el conjunto de pruebas completo.
El flujo de trabajo se detiene antes de la planificación de Git, la publicación o la compilación del instalador si falla alguno de los dos pasos.

Vista previa sin cambiar archivos:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -WhatIf
```

Compilar la arquitectura seleccionada:

```powershell
.\scripts\build-all-installers.ps1 -Variant x64 -Version 1.5.0
```

### Confirmar, insertar y publicar {#commit-push-and-release}

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -Commit
.\scripts\build-all-installers.ps1 -Push
```

`-Commit` y `-Push` intentan hacer confirmaciones centradas por área funcional. El script conserva los
cambios ya preparados como primera confirmación y, después, agrupa los cambios restantes por archivo completo. Nunca
crea automáticamente fragmentos de archivos parciales. Los posibles cambios de nombre u otras expansiones de rutas ambiguas se
mantienen juntos en una confirmación de versión residual.

Con `-Push`, si se omite `-Version`, se incrementa el número de revisión de la última etiqueta local estable,
etiqueta de origin o versión de GitHub, incluidos los borradores (por ejemplo, `v1.5.0` se convierte en `v1.5.1`). Pasa
`-Version` para invalidar esa selección. Después, el script pregunta si la versión de GitHub debe ser:

- **Borrador:** se carga para revisarla sin publicarla oficialmente.
- **Publicada:** se publica oficialmente y se marca como la más reciente.

Para un funcionamiento desatendido:

```powershell
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Draft
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Published
.\scripts\build-all-installers.ps1 -Push -SkipRelease
```

El generador de nivel inferior sigue disponible en `installer\build-installer.ps1` para empaquetar directamente x64/x86.

### Publicar el sitio de descarga autenticado {#publish-the-authenticated-download-site}

El flujo de publicación en Azure es independiente de las versiones de GitHub:

```powershell
.\scripts\publish-to-azure.ps1 -Version 1.5.0
```

Compila los instaladores x64/x86, crea un ZIP portátil x64, carga los artefactos y actualiza con precisión solo la tarjeta de Disk Activity Monitor en el sitio estático existente.
