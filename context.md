# Closing Time · contexto del proyecto

Closing Time es un juego de terror 3D en primera persona. El flujo configurado empieza en el menú, continúa con un turno nocturno en una tienda y lleva a un segundo mapa con inventario, equipamiento y eventos de iluminación.

El proyecto usa Unity **6000.5.4f1**, URP **17.5.0**, Input System **1.19.0**, AI Navigation **2.0.13** y ProBuilder **6.1.2**. Las versiones del proyecto se registran en [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) y [manifest.json](Packages/manifest.json).

## Escenas

Las tres escenas de `Assets/Scenes` están habilitadas en este orden en [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset). La carpeta `Assets/_Recovery` y la demo en `Assets/6twelve` quedan fuera de este recorrido.

### 0 · MenuInicio

- La escena contiene una cámara y el objeto **Control del menú**. `MenuInicio.cs` genera la interfaz al iniciar y carga `Assets/Scenes/SampleScene.unity` de forma asíncrona al pulsar **Jugar**.
- **Créditos** abre una vista que admite volver con Escape. **Opciones** está desactivado y **Salir** cierra el juego o detiene Play Mode. El menú admite navegación con ratón, teclado y mando mediante Input System.
- El fondo y los recursos del menú están en `Assets/Resources/MainMenu`. [Escena](Assets/Scenes/MenuInicio.unity) · [Código](Assets/Scripts/UI/MenuInicio.cs) · [Documentación y validación](MENU_INICIO.md)

### 1 · SampleScene

- Primer nivel jugable. Incluye la tienda, el almacén, el exterior, el monstruo y un NavMesh con datos guardados en `Assets/Scenes/SampleScene`. Usa `Assets/Player/Player.prefab` para el jugador en primera persona.
- `[MUNDO_1_MANAGER]` agrupa el director del turno, HUD de tareas, monitor de caja, sistema de paquetes, tormenta y transición. La cinemática del gerente abre el turno. La meta inicial es atender a dos clientes y habilitar el paso al almacén. El flujo continúa con reposición de anaqueles, la llegada de un cliente durante la tormenta, el regreso a caja y el clímax que da paso al segundo nivel. [DirectorTurno](Assets/Scripts/Mundo1/DirectorTurno.cs)
- `-- SISTEMA TIENDA --` contiene `TiendaManager` y `CajaRegistradoraUI`. La escena incluye cuatro componentes de clientes guionados y deja inactivo `SPAWNER_CLIENTES`. `NavMeshSurface` y `GestorRutas` dan soporte al desplazamiento por la tienda. Las definiciones de productos están en `Assets/Data/Productos`.
- El jugador usa WASD y ratón, Shift para esprintar hacia delante y Espacio para saltar. E participa en interacciones de caja, recogida y puertas, con comportamiento según el objeto y el componente que lo procesa. El prefab incluye la cámara y el rig de brazos. [Brazos y controles](BRAZOS_PRIMERA_PERSONA.md)
- `TransicionNivel` y el objeto `Colocar_Nombre_Siguiente_Mapa` apuntan a `NIvelHarold`. El valor de `ConfiguracionSiguienteMapa` tiene prioridad en la transición. [Escena](Assets/Scenes/SampleScene.unity) · [Transición](Assets/Scripts/Mundo1/TransicionNivel.cs)

### 2 · NIvelHarold

- Segundo mapa, con oficinas, enfermería, baño, cocina, sala de presentaciones y zona de investigación. Usa geometría de ProBuilder y assets de `Assets/AssetsNivelHarold`. El perfil de posprocesado se asigna en `GlobalVolume`.
- Comparte el prefab `Player` con el primer nivel y añade `JugadorRecolectorHarold`, `VidaJugador` y `ControladorEquipamiento` como componentes de la instancia. `InventarioJugador` y la interfaz de inventario, vida, interacciones y notificaciones se configuran en esta escena.
- E recoge objetos con una definición de inventario. Las teclas 1–9 equipan un objeto, 0 lo guarda y F ejecuta su acción, como alternar la linterna. Las definiciones incluyen linterna, caja de herramientas y dos tarjetas. [Scripts del nivel](Assets/AssetsNivelHarold/Scripts) · [Definiciones](Assets/AssetsNivelHarold/DefinicionObjetos)
- La cámara corporal reutiliza `RetroCameraOverlay` y arranca encendida. C alterna el visor y su efecto URP. En el HUD, la vida queda arriba a la izquierda, sobre la estamina. Las tareas se muestran arriba a la derecha y el inventario se dispone en una fila abajo al centro. Los diálogos aparecen encima del inventario y las notificaciones de recogida encima del diálogo.
- `ControladorEnergiaHarold` inicia el nivel con un apagón y la tarea de buscar una linterna. La primera visita a cada uno de los puntos `Energia1`, `Energia2` y `Energia3` reproduce el diálogo sobre la caja de herramientas. Con la caja en el inventario, pulsa E junto a cualquiera de los puntos para equiparla y reparar durante cinco segundos. Alejarse o cambiar de objeto cancela el intento. Completar la reparación reenciende la iluminación y tacha la tarea. [Escena](Assets/Scenes/NIvelHarold.unity) · [Controlador de energía](Assets/AssetsNivelHarold/Scripts/ControladorEnergiaHarold.cs)

### Acceso con IdBoss y brillo de proximidad

- Restablece la energía para usar `LectorTarjeta`. Equipa una tarjeta con su tecla de ranura. Acércate al lector y mira hacia él hasta que aparezca **E · Presentar tarjeta**. `IdBoss` abre las dos puertas y `IdMcLovin` muestra acceso denegado. Las tarjetas se conservan en el inventario.
- Con una tarjeta equipada, F muestra su imagen ampliada al centro de la pantalla. F o Escape cierra la inspección. Cambiar o guardar la tarjeta también la cierra. F sigue ejecutando la acción de la linterna cuando está equipada.
- `ControladorAccesoHarold` está enlazado a las instancias guardadas `LectorTarjeta`, `corrediza1` y `corrediza2`. Cada puerta espera la jerarquía del FBX `corrediza.fbx`, donde `Sliding door` contiene la manija.
- En **ControladorBrilloHarold → Radio Activación** se puede ajustar el alcance del brillo durante Play Mode. Empieza en **3 m** y **0** desactiva el efecto. Se aplica a los recogibles, a los puntos de energía pendientes y al lector mientras espera autorización. El punto de referencia es la cámara del jugador. El shader URP dibuja una silueta verde visible detrás de muros y los modelos conservan sus materiales.


### Escondites durante la persecución

- Cuando un `MonstruoWarehouse` persigue al jugador, **E · Esconderse** aparece junto a los muebles llamados `desk` o `mesa`, incluidas sus copias numeradas. El acceso se ofrece si hay espacio para la postura agachada y el paso está libre.
- Mientras el jugador está oculto, la IA existente deja de detectarlo y capturarlo. **E** sale por el punto de entrada cuando el paso está libre. El componente `EsconditeHarold` en el jugador permite ajustar el alcance, la altura y el radio.
- El segundo apagón activa el acecho y permite usar los escondites de `NIvelHarold`. La comprobación del recorrido completo queda pendiente en Play Mode.

### Segundo apagón y persecución

- `SampleScene` monta el monstruo en la propia escena con un `NavMeshAgent`, el FBX `FinalMonster 1.fbx`, el material `Monstruo`, el controlador de animación `MonstruoCaminar` y el script `MonstruoWarehouse`. El agente recorre el NavMesh específico del almacén y el susto original devuelve al jugador a la tienda. [Escena](Assets/Scenes/SampleScene.unity) · [MonstruoWarehouse](Assets/Scripts/MonstruoWarehouse.cs)
- En `NIvelHarold`, `PersecucionHarold` reutiliza el modelo, la animación y la secuencia audiovisual del susto. Genera un NavMesh propio y activa el segundo apagón **30 s** después de que terminen de abrirse las dos puertas. Los diálogos editables del guion son **Segundo apagón** y **Fin del acecho**.
- En patrulla, el monstruo elige un destino local con una ruta completa y una separación mínima. Cambia de destino al llegar, si se atasca o al cumplirse el intervalo de patrulla. Si no encuentra ruta, vuelve a intentar en medio segundo. Para usar un NavMesh horneado en el editor, asigna un NavMeshSurface activo al campo Superficie Navegacion de PersecucionHarold. Si el campo queda vacío, se genera en tiempo de ejecución. Cuando el jugador está expuesto, el monstruo lo persigue dentro de un radio de detección de **10 m**. Cada **10 s** gana **5 m** de detección y **2 m/s** tanto al patrullar como al perseguir. La interferencia VHS y el temblor de SampleScene aumentan suavemente cuando el monstruo se acerca, con intensidad reducida para mantener visible el entorno. Si alcanza al jugador expuesto, el susto quita **25 de vida** y busca una posición transitable al azar a unos **5 m** del punto del ataque. Si no hay una posición libre, el jugador conserva su posición y el monstruo entra igualmente en recarga durante **4 s**.
- El segundo apagón habilita los puntos que siguen pendientes. Reparar uno devuelve la luz y retira al monstruo. `PersecucionHarold` expone los tiempos y el daño en el Inspector. [PersecucionHarold](Assets/AssetsNivelHarold/Scripts/PersecucionHarold.cs)
- Leer el correo de servidores y completar la reparación del primer acecho hacen visible la llave maestra. Recogerla habilita el sabotaje. Tras 30 segundos sin resolver el paso obligatorio, el HUD señala los destinos pendientes incluso si están fuera de cámara. Las fuentes pendientes de corte se resaltan en rojo dentro del radio de brillo y se desactivan con E desde el radio de interacción. El tercer corte provoca el apagón final y activa tres monstruos con radios iniciales de 10, 20 y 30 m. Cada 30 segundos ganan 4 m/s de velocidad y 10 m de detección. Los puntos de aparición se asignan en `PersecucionHarold`. Por defecto busca `Salida1`, `Salida2` y `server`, con las corredizas como respaldo para las salidas. Durante el apagón final, pulsa E a menos de 2,5 m horizontales de una salida con la llave maestra equipada. La primera que pruebes queda trabada y la otra abre con el fundido blanco «ESCAPASTE». El punto de control previo a las corredizas reinicia el sabotaje, los acechos y el intento de salida.

### Punto de control

- El lector registra la posición y la orientación del jugador justo antes de abrir las corredizas. Al llegar a cero de vida, se muestra una pantalla negra de derrota y el jugador reaparece en el punto de control con vida y estamina completas.
- En el reintento se conservan el inventario y la primera reparación. Se cierran las puertas y se reinician el segundo apagón y la persecución. Volver a pasar IdBoss inicia otra cuenta de 30 segundos. El punto de control vive en la sesión actual.
- Al caer dos metros por debajo de los pisos, aparece «TE PERDISTE EN LA OBSCURIDAD». Antes del primer punto de control se reinicia el nivel. Después se vuelve al punto de control más reciente.

## Escribir el guion de NIvelHarold

En `SampleScene`, `CinematicaGerente` tiene sus líneas en campos del Inspector y decide cuándo mostrarlas. Por cada línea llama a `HUDTareasMundo1.MostrarSubtitulo(texto, segundos)` y espera a que el HUD termine antes de lanzar la siguiente. `DirectorTurno` usa ese mismo HUD para avisos durante el turno y actualiza las tareas por ID según el progreso del jugador. El HUD escribe letra por letra y puede emitir un sonido por varios caracteres. Espacio, E o clic revelan el texto completo de la línea actual. Los segundos de lectura empiezan cuando la línea ya está visible. [CinematicaGerente](Assets/Scripts/Mundo1/CinematicaGerente.cs) · [DirectorTurno](Assets/Scripts/Mundo1/DirectorTurno.cs) · [HUD compartido](Assets/Scripts/Mundo1/UI/HUDTareasMundo1.cs)

En `NIvelHarold`, selecciona **Canvas → Guion Nivel Harold** en el Inspector. El controlador de energía usa los diálogos editables del índice 0 (**Entrada**), 1 (**Punto de energía**) y 2 (**Energía restablecida**). El objetivo inicial es **Encuentra la linterna**. La entrada, la primera fuente, las reparaciones, el acceso, los apagones y el sabotaje reproducen diálogos de orientación. Cerrar por primera vez cada correo o el informe muestra un recordatorio breve de la pista.

1. En **Tareas Iniciales**, asigna a cada objetivo un ID único y una descripción. Si asignas **Objeto Objetivo**, recogerlo tacha la tarea. Para un objetivo como llegar a una sala, el código del evento puede llamar a `HUDTareasMundo1.MarcarTareaCompletada(id)`.
2. En **Diálogos**, crea una entrada por momento del guion. En cada **Línea** escribe el personaje y el texto, por ejemplo «Radio: ¿Me recibes?», y el tiempo de lectura en **Segundos En Pantalla**.
3. Activa **Reproducir Primer Diálogo Al Iniciar** para reproducir la entrada de índice 0 al cargar. Para las escenas posteriores, conecta un UnityEvent de tu interacción o zona a `GuionNivelHarold.ReproducirDialogo(int)` y asigna su índice. El primer diálogo es 0, el segundo 1. La secuencia avanza al terminar cada línea. Si llamas a otro diálogo durante una secuencia, el nuevo la sustituye.

[GuionNivelHarold](Assets/AssetsNivelHarold/Scripts/GuionNivelHarold.cs)

## Hallazgos para verificar

1. **Alta prioridad · prefab del HUD retro en SampleScene.** La instancia `[Canvas_CamaraRetro]` apunta al GUID `5c925658d708800409ca3aa806877a17`. La revisión de los archivos `.meta` del proyecto y los paquetes locales no encontró ese GUID. Conviene comprobar en Unity cómo se carga la instancia y si la cinemática, el visor corporal y su posprocesado conservan las referencias necesarias. [Referencia serializada](Assets/Scenes/SampleScene.unity#L20891)
2. **Alta prioridad · enlace de la barra de vida en NIvelHarold.** El archivo y la clase se llaman ahora `UIControlarVida`, en consonancia con la referencia serializada en la escena. El GUID del script se conservó. Queda pendiente comprobar en Play Mode que la barra responde a los cambios de vida. [Componente en la escena](Assets/Scenes/NIvelHarold.unity#L26826) · [Script](Assets/AssetsNivelHarold/Scripts/UIControlarVida.cs)
3. **Integración entre escenas.** Probar el flujo desde **Jugar** hasta la carga de `NIvelHarold`. Al entrar, comprobar los controles, el inventario y la interfaz. Algunos caminos de creación de UI en `CajaRegistradoraUI` y `HUDTienda` pueden conservar objetos con `DontDestroyOnLoad`, por lo que conviene revisar si la ruta real deja objetos de la tienda o duplica el EventSystem. [CajaRegistradoraUI](Assets/Scripts/SistemaVentas/CajaRegistradoraUI.cs) · [HUDTienda](Assets/Scripts/SistemaVentas/HUDTienda.cs)

## Referencias y alcance de la revisión

- [GEMINI.md](GEMINI.md) describe el flujo de diagnóstico con Unity MCP. En esta revisión el servicio no respondió en `localhost:8080`. El análisis se basa en escenas guardadas, prefabs, metadatos, configuración y código. Quedan pendientes la ejecución en Play Mode y la comprobación visual del resultado.
- [MENU_INICIO.md](MENU_INICIO.md) documenta la pantalla inicial y su prueba de integración. [BRAZOS_PRIMERA_PERSONA.md](BRAZOS_PRIMERA_PERSONA.md) explica el rig, la recogida y el empuje de puertas. [ORIGEN.md](Assets/Art/FirstPersonArms/ORIGEN.md) registra la procedencia de los brazos.
- `Assets/Editor` incluye validadores para menú, brazos, caminata y monstruo. Los métodos disponibles para ejecutar desde Unity son `MenuInicioValidation.Run`, `BrazosValidation.Run`, `CaminataValidation.Run` y `MonsterValidation.Run`. Estas pruebas quedan pendientes de ejecución.
