# ARCO_2 — Contexto de desarrollo para Claude

## Qué es este proyecto

**ARCO_2** es una aplicación de escritorio en **VB.NET (.NET 4.7.2, Windows Forms)** para diseño estructural de elementos de concreto reforzado según la norma **NSR-10 (Colombia)**.

El flujo principal es:
1. El usuario importa un Excel exportado desde **ETABS** (modelos E17 o E23)
2. Selecciona combinaciones de carga para diseño
3. El programa verifica y diseña: vigas, columnas, muros, pilas, losas, escaleras
4. Se exportan resultados a Excel y se generan reportes

El usuario es el ingeniero estructural y desarrollador principal. El archivo de proyecto se guarda como `.esm` con `BinaryFormatter`.

---

## Estructura del repositorio

```
DiagramaInteracción/          ← proyecto VB.NET principal
  Clases/                     ← modelo de datos (serializable)
    Columnas/
    Muros/
    MurosNoEstructurales/
    cVigas.vb, cViga.vb, cFrame.vb ...
  Formularios/
    01_Pilas/
    02_Columnas/
    03_Losas/
    04_Escaleras/
    05_MurosNoEstructurales/
    06_Muros/
    08_VigasFundacion/
    09_Vigas/                 ← servicios de lógica (VigaService, DiagramaService, GeometryService)
    10_AnalisisSeccion/
    11_Nervios/               ← NervioService, NervioDiagramaService
    Complementos/             ← infraestructura de UI compartida (ver abajo)
  Servicios/                  ← importación ETABS, transformación de datos, export Excel
    Form_00_PaginaPrincipal.vb
    Form_09_Vigas.vb
    Form_AyudaImportacion.vb
  Funciones/
    Funciones_00_Varias.vb    ← utilidades generales, AreaRefuerzo(), detección E17/E23
    Funciones_02_Columnas.vb  ← cálculo de DI, cortante, DistribuirBarrasConEsquinas
    Funciones_Muros.vb
    Logger.vb                 ← logging centralizado (archivo + Debug.Print)
  eNum/eNum.vb                ← todas las enumeraciones del proyecto
  Programa_ARCO.vbproj
```

---

## Convenciones críticas

### C/D vs D/C
- La empresa usa **C/D (Capacidad/Demanda)**. Un valor ≥ 1.0 significa que cumple.
- Internamente `F_Interaccion` almacena **D/C** (Bresler lineal). Al mostrar al usuario siempre convertir: `cd = 1 / F_Interaccion`.
- En el diagrama 3D biaxial se usa el criterio **elíptico** para colorear: `DC_e = sqrt((M3/φMn3)² + (M2/φMn2)²)`, que es geométricamente consistente con la superficie mostrada.

### Combinaciones de diseño
Cada módulo tiene su propia lista de combinaciones de diseño seleccionadas por el usuario:
- Columnas: `proyecto.Elementos.Columnas.ListA_Combinaciones_Design`
- Muros: `proyecto.Elementos.Muros.ListA_Combinaciones_Design`
- Vigas: seleccionadas en dialog independiente

**Regla importante:** Las combinaciones de diseño solo están disponibles DESPUÉS de que el usuario abre el diálogo de selección. Cualquier cálculo que dependa de ellas debe hacerse en `Obtencion_Macroparametros()` o en el `Button_Click` de guardar, **nunca** en el loop de carga de fuerzas.

### Áreas de barras (mm²)
`#2=32.3, #3=71.0, #4=129.4, #5=199.7, #6=284.3, #7=387.1, #8=509.7, #10=817.4`

Siempre usar `AreaRefuerzo("#N")` de `Funciones_00_Varias.vb`. Nunca hardcodear.

### Umbral de cumplimiento — único en todo el programa
`C/D >= 0.90` cumple. Definición única: **`Funciones_00_Varias.UMBRAL_CD`**.
Aplica a vigas, columnas, muros, pilas y nervios, y a todas las vistas
(tablas, resúmenes, planta interactiva, gráficas y reportes .docx/.xlsx).
Única excepción documentada: los límites de **ALR** (0.30 columnas,
0.35 muros), que no son C/D sino relaciones de carga axial.
No introducir umbrales locales: hasta 2026-09-15 convivían 0.9 y 1.0 y el
mismo elemento salía con veredictos distintos según dónde se mirara.

---

## ETABS: detección E17 vs E23

El programa soporta dos versiones de exportación de ETABS:

| Hoja | E17 | E23 |
|------|-----|-----|
| Joints | "Joint Coordinates" | "Objects and Elements - Joints" |
| Frames | "Connectivity - Frame" | "Objects and Elements - Frames" |
| Secciones | "Frame Assignments - Sections" | "Frame Assigns - Sect Prop" |
| Fuerzas vigas | "Beam Forces" | "Element Forces - Beams" |
| Fuerzas columnas | "Column Forces" | "Element Forces - Columns" |
| Fuerzas muros | "Pier Forces" | "Pier Forces" (misma, columnas distintas) |
| Diseño muros | "Shear Wall Pier Summary" | "Pier Dgn Sum" |

Usar `ObtenerHojasExcel()` y `ResolverNombreHoja()` de `Funciones_00_Varias.vb` para detección automática.

### Índices de fuerzas E23 (columnas Frame)
`"Element Forces - Columns"`: Story(0), Column(1), UniqueName(2), OutputCase(3), CaseType(4), StepType(5), StepNum(6), Station(7), **P(8), V2(9), V3(10), T(11), M2(12), M3(13)**

### Índices de fuerzas Pier
`"Pier Forces"`: Story(0), Pier(1), OutputCase(2), CaseType(3), StepType(4), Location(5), **P(6), V2(7), V3(8), T(9), M2(10), M3(11)**

---

## Módulo de Columnas

### Clases clave
- `cColumnas`: contenedor, flags `Elementos_Frame`/`Elementos_Pier`, `ListA_Combinaciones_Design`
- `Columna`: Name_Elemento, Lista_Tramos_Columnas
- `Tramo_Columna`: B_Plano, H_Plano, fc, Lista_Combinaciones, Lista_DI_M3_P_Phi, Lista_DI_M2_P_Phi, Lista_DI_M3_Phi, Lista_DI_M2_Phi, F_Interaccion (D/C Bresler), Combo_Gobernante_DI

### Formularios
- `Form_02_PagColumnas.vb`: importación (Button2_Click = Calcular), mixto Frame+Pier
- `Form_02_00_PagInfoColumnas.vb`: ingreso de refuerzo y verificación
- `Form_02_02_DiagramaColumna.vb`: diagrama de interacción 2D + tabla de combinaciones
- `Form_02_03_DI_3D.vb`: diagrama de interacción biaxial 3D (surface P-M3-M2, rotación interactiva)
- `Form_02_01_ResultadosColumnas.vb`: resultados + export Excel

### Funciones clave (`Funciones_02_Columnas.vb`)
- `FuncionDiagramaColumna(tramo, fy, Es, estacion, Optional combosDiseno)`: genera diagrama DI. Acepta lista de combos de diseño para filtrar.
- `DistribuirBarrasConEsquinas(B, H, N)`: distribuye N barras garantizando 4 en esquinas + intermedias proporcionales por cara. Usar esta (no `DistribuirBarrasPerimetro`).
- `InterpolarMnEnPu(listaP, listaMn, pVal)`: interpola capacidad φMn dado un Pu.

### Bug resuelto julio 2026
- Frame+Pier: `Columna = New Columna()` al inicio del loop (era `Public Shared`, acumulaba entre calls)
- Índices forces E23: P=8, V2=9 (antes estaban off by 1)

---

## Módulo de Muros

### Clases clave
- `Muro`: Label, Lista_Secciones, Ref_Modificado_Muros (bool: tiene refuerzo), ListA_Combinaciones_Design
- `SeccionMuro`: S_Patron (bool: es sección maestra/principal), Lista_Combinaciones, Vu
- `ElementoBorde`: EB_I_Top/Bot, EB_D_Top/Bot, cada uno con L_EB, Barras_L (Barras_2..Barras_10), RefH

### Formularios
- `Form_06_PagMuros.vb`: importación y cálculo, `Obtencion_Macroparametros()` — aquí se calcula Vu y otros parámetros post-selección de combos
- `Form_06_00_PagInfoMuros.vb`: ingreso de refuerzo por sección
- `Form_06_01_ResultadosMuros.vb`: resultados
- `Form_DiagramaInteraccionMuro.vb`: diagrama P-M interactivo
- `Form_SeccionMuroViewer.vb`: sección transversal GDI+
- `Form_Reporte_Resumen_Muros.vb`: 4 tabs + export Excel (ClosedXML)
- `Form_Reporte_Ejecutivo_Muros.vb`: resumen ejecutivo plano, checkbox "solo con observaciones"

### Índices DataGridView en `Form_06_00_PagInfoMuros.vb` (`Tabla_Info_EBorde`)
El mapeo de celdas es crítico — Button4_Click (guardar) y SelectedIndexChanged (mostrar) deben coincidir exactamente.
Desde 2026-11-28 los índices viven en **`Form_06_00_PagInfoMuros.ColEB`** (`I_Lh`=7, `I_B2..I_B10`, `I_Ramas`,
`I_BarraRamas`, `I_AsEq`, `I_Sep`, `I_Tipo`=20; el bloque D igual desde `D_Lh`=21). **No escribir números sueltos.**
`VerificarColumnasEB` compara con los encabezados del Designer al abrir (y en `InfoMurosColumnasEBTests`). Con números
sueltos el bucle que pinta las barras de D recorría 21–28 (Long. EBD sí, #10 no).

### Filtro combo `C_Lista_Secciones_Principales`
Solo mostrar muros que tienen `Ref_Modificado_Muros = True` **Y** al menos una sección con `S_Patron = True`.

### Flexo-compresión: factor DEFINITIVO (único en todas las vistas)
Dos lecturas por extremo (Top/Bot): **ρcol/ρreq** y **C/D del diagrama de
interacción** (`Factor_Demanda_Flexo_*`). Regla (`MurosResumenService.FactorFlexoDefinitivo`):
- ambos cumplen → el **menor** · uno cumple → **el que cumple** · ninguno → el **mayor**
- uno sin dato → el otro; ninguno → NaN ("sin dato"). Se compara redondeado a 2 decimales.

`FlexoExtremo(sec, esTop)` da las tres lecturas; `FlexoDefinitivoSeccion(sec)` el
peor extremo. `F_Flexo_Top/Bot` guarda el definitivo. Lo leen Resultados (Flexo y
Piso a Piso, con columnas para ρreq, ρcol, ρcol/ρreq, C/D DI y definitivo), el Resumen
por muro, la planta, el dashboard, el Resumen Ejecutivo y los reportes. **No decidir
con ρ ni con el DI por separado**: hasta 2026-11-27 unas vistas usaban uno y otras el
otro, y el mismo piso salía con veredictos opuestos.

El C/D del diagrama usa `MuroService.DemandaPM`: Pu **con signo** en la sección
Top/Bot (el diagrama llega a Pmin = −fy·As). Antes usaba |P|: la tracción se evaluaba
como compresión, que por debajo del balanceado aumenta φMn (del lado no conservador).

### Diagrama de interacción rectangular: meseta HORIZONTAL en 0.8·P₀
`Funcion_Diagrama_Interaccion` (muros, columnas, vigas de fundación, SRectangular)
recorre también **c > H** y busca por bisección el c\* donde la curva real corta
0.8·P₀ (NSR-10 C.10.3.6). La meseta va de (0, 0.8·P₀) a (Mn(c\*), 0.8·P₀). Hasta
2026-11-27 el barrido empezaba en c = H: en un muro Pn(H) ≈ 0.65·P₀, el recorte
nunca actuaba y el tope se unía con una **diagonal** (le quitaba más de la mitad
de φMn a P = 0.75·P₀).

**φ único:** `PhiFlexoCompresion(εt, εy)` en `Diagrama_Interaccion_Rectangular.vb`
(εt ≤ εy → 0.65; εt ≥ 0.005 → 0.90; lineal entre ambos; εt **con signo**). La usan
el motor rectangular, el módulo 10 (rotado, circular, punto balanceado) y pilas.
Hasta 2026-11-27 cada motor tenía la suya: `Math.Abs(εt)` subía φ con la barra
comprimida, y el motor rectangular cerraba en 2.5·εy = 0.00525, así que φ llegaba a 0.92.

**Módulo 10** (`DI_Rectangular10` con θ ≠ 0, `DI_Circular10`): misma meseta horizontal
(0.80·P₀ con estribos, 0.85·P₀ en circular) vía `AgregarTramoMeseta`. `DatosDI10.P0` =
P₀ **teórico** y `PhiP0` = φPn,max. Antes, con θ = 0, "P₀ nominal" mostraba 0.8·P₀.

**Secciones circulares — espiral vs estribos cerrados** (desde 2026-11-28):
`PhiFlexoCompresion(εt, εy, espiral)` → φc = 0.75 espiral / 0.65 estribos; `DI_Circular10(..., espiral)`
→ tope 0.85·P₀ / 0.80·P₀. `PilaService.DiagramaInteraccionCircular` ya **no** tiene motor propio:
delega en `DI_Circular10` (antes ~10 puntos, arrancaba en P₀). En Pilas lo elige el usuario en
Opciones → "Condiciones del proyecto" (`cPilas.Transversal_Circular`; .esm viejo = estribos, lo que
calculaba antes) y `PilaService.CalcularDIyFlexo` es la única ruta DI + flexo. Columnas circulares
usan `tramo.TipoTransversal`; el módulo 10, espiral por defecto.

**Motor de fibras (`EvalFibras`):** desde 2026-11-28 también usa `RefuerzoSimple.FyEfectivo` (malla 490). Fy = 0 → fy
general, así que el módulo 10 queda idéntico (`FibrasFyPorBarraTests`).

**Malla electrosoldada en el DI de muros:** `MuroService.RefuerzoParaDI(sec, esTop)` = barras +
`BarrasMalla` (alambres virtuales cada 0.15 m, área total = Acero_T·Lw, la misma de la cuantía).
DI, eje neutro c y "Ver Sección" leen esa lista; `ListaRefuerzoCompleto_*` **no** guarda la malla.
**fy por barra:** malla **490 MPa** (`MuroService.FY_MALLA`), barras 420. `RefuerzoSimple.Fy` (0 = el fy
general) lo respetan `Funcion_Diagrama_Interaccion` y `CalcularEjeNeutroDadoP`. Capas de las barras
verticales: `MuroService.CapasVerticales` (horizontal → malla → 2 si el total es par); antes, con capas
del horizontal en 0, las barras verticales no entraban al diagrama.
`StringToMallaTipo` acepta "D-084" (el combo lo ofrece así y hasta 2026-11-28 lanzaba excepción).

En muros el diagrama + C/D de una sección se arma **solo** en
`MuroService.ActualizarDiagramaYFactor` (Información Muro, las dos pasadas, y
"Ver Diagrama P-M", que recalcula al dibujar). No dibujar `Lista_Mn_*`/`Lista_Pn_*`
guardadas: un .esm calculado con un motor anterior las trae viejas, y eso hacía
que "Ver Diagrama P-M" y "Ver Sección Muro" mostraran diagramas distintos.

### Elementos de borde: qué combinaciones entran a cada criterio
- **Deformaciones (C.21.9.6.2)**: c tiene que ser consistente con δu. Muro en
  **X** → solo combinaciones de **sismo X principal**; muro en **Y** → **sismo Y
  principal**. Convención de la empresa: `OrtX` = 1.0·SismoX + 0.3·SismoY, así que
  `(27_d) 1.2CM+1.0OrtX+…` es de muros en X. `MuroCombinacionesCService` las
  propone por el nombre y el usuario las valida en `Form_Muros_CombinacionesC`
  (se abre tras elegir las combinaciones de diseño, y desde Opciones). Viven en
  `cMuros.Lista_Combinaciones_C_X/_Y` + `Combinaciones_C_Validadas`.
- **Esfuerzos (C.21.9.6.3)**: todas las combinaciones de diseño, cada una por
  separado. El σ que decide es el de `MuroCService.SigmaChequeo` (misma fuente
  ARCO/ETABS que c); la tabla de resultados muestra ese mismo valor.
- `c` solo depende de Pu (`CalcularEjeNeutroDadoP`). Sin el filtro gobernaba la
  combinación con más compresión (1.4CM o el sismo ortogonal). Hasta 2026-11-27 era así.
- **Trampa:** en `DetalleCombinaciones_UnLado` una lista vacía significa "todas".
  Para c usar `CalcularC_SeccionPorDireccion`, que devuelve False si no hay
  combinaciones en la dirección del muro.
- **Signos de P en muros:** ETABS `Pier Forces` da **P < 0 = compresión**. La
  importación invierte UNA vez con `MuroCService.PDesdeETABS`; de ahí en adelante
  (P_Top/P_Bot, motor de c, σ) compresión > 0. `Importar_Datos_de_Excel` deja el
  valor crudo; la inversión de `Funciones_00_Varias` es de Pilas. No invertir otra vez.
- `P_Top/P_Bot` llevan signo (compresión > 0, **tracción < 0**; `P_ConSigno`).
  Antes eran |P| y la tracción por volcamiento entraba como compresión. Los .esm
  viejos necesitan reimportar Pier Forces.
- δu/hw mínimo **0.007** (DMO 0.0035). El `/0.9` de `EB_Esf` es el umbral de
  aceptación de la empresa, no de la norma: se conserva.
- Dirección del muro: `DireccionPorAngulo(AxisAngle)` por |sen| vs |cos| (antes
  "ángulo > 10 → Y", que marcaba como Y un muro a 180°).

### Laboratorio de elementos de borde — EXPERIMENTAL (desde 2026-11-28)
`Formularios/06_Muros/LaboratorioEB/` (`ARCO.LaboratorioEB`), documento `docs/laboratorio-eb.md`.
Herramienta de estudio, **solo lectura**: no alimenta el diseño ni escribe en el `.esm`.
Métodos A (NSR-10, normativo), B (altura restante, comparativo), C–F (investigación) y G (fibras),
cada resultado con su clase y su **TipoC** (Nominal ≠ Demanda); sin C no hay índice.
Cnom = `CalcularEjeNeutroDadoP`; Cdemanda = `EjeNeutroBajoCurvatura10` (envoltorio de `EvalFibras`).
**Trampa:** con concreto que se descarga, P(c) no es monótona: se barre hasta el primer cruce, y
con el modelo no confinado, εc > 0.003 = estado no admisible. δu = `D_Techo_X/Y` (lo escribe el usuario);
el perfil por piso sale de los **desplazamientos** de ETABS (Story Max Over Avg Displacements, o Diaphragm CM;
las derivas se calculan de ellos; Story Drifts solo de respaldo) vía `DesplazamientosLab`, por nombre de piso y
relativo a la base del muro. La hoja se guarda en `TablasEtabs.TablaDesplazPiso` (`<OptionalField>`): la toma la
importación de Pier Forces si viene en el mismo Excel y, si el proyecto no la tiene, el laboratorio la **pide** al abrir.
Es la única escritura del laboratorio (dato de entrada, como Pier Forces): nunca refuerzo ni resultados. Interfaz: Resultados de muros → Herramientas → "Laboratorio de elementos de borde"
(`Form_LaboratorioEB`: muro de referencia o un muro del proyecto vía `MuroLabFactory`, Pu = el del c de
ARCO, así que Cnom = c de ARCO; la lectura compara "ARCO hoy" con el método A; el cálculo lo orquesta `EvaluadorLabEB`, y
`EvaluarTodos` + `LecturaLabEB` dan el modo comparar y la lectura para decidir).
"Exportar reporte" (`ReporteLabEB`, ClosedXML, `LaboratorioEBReporteTests`): Resumen (parámetros, lectura, tabla A–G,
hipótesis), Por nivel, Perfil (u, Pu, Cnom, Cdemanda, LEB,h) y Gráficas. Exporta lo que está en pantalla, **no recalcula**,
y cada hoja lleva la leyenda de herramienta experimental.
**UI propia, no MS Chart** (`LabEB_UI_*`: diagramas GDI+ con cursor y tarjeta, sección con ε, KPI,
tema oscuro/claro). **DPI:** ARCO es *DPI unaware* a propósito (app.manifest); el laboratorio se abre
con `Form_LaboratorioEB.Abrir(owner, proyecto)`, que crea **solo esa ventana** en per-monitor v2
(`DpiLab`) y escala todo con `_esc`. Fuentes en **píxeles** ya escalados (`DibujoLab.Fuente`): en
modo mixto no confiar en los puntos. VB no distingue mayúsculas: un helper `E()` choca con el
parámetro `e` de `OnPaint`, y `Byte − Byte` desborda (mezclar colores en `Integer`).

### Reporte Inicial de Muros (desde 2026-12-03) — plantilla de la empresa + redacción de ARCO
En el código y el documento sigue como **"Informe de Estado"** (archivos, clases, marcadores, plantilla,
campo `cMuros.PerfilDerivasInforme`); el ingeniero y el `.docx` ven **"Reporte Inicial de Muros"**: los
identificadores de BinaryFormatter no se tocan para no romper `.esm` ya guardados. El título del `.docx`
viene horneado en la plantilla y se reemplaza al vuelo en `InformeEstadoMurosService.RenombrarTituloARReporteInicial`
(a nivel de **párrafo**, no de Text, porque el header está partido en varias corridas; test
`TituloDocx_ReemplazadoPorReporteInicialDeMuros`). Nombre por defecto del `.docx` =
`Reporte_Inicial_[Codigo]_[Nombre]_yyyyMMdd` (`Form_InformeEstadoMuros.NombreArchivoPorDefecto`).
- **Checklists "Info. Recibida" y "Detalles de Avance"** persisten en `cMuros.ChecklistInfoRecibida` /
  `.ChecklistDetallesAvance` (`<OptionalField> List(Of ItemChecklistInforme)`, `<Serializable>`). Se cargan
  emparejando por `Detalle` y se guardan en vivo (SelectedIndexChanged + TextChanged) como `PerfilDerivasInforme`.
- **Código del proyecto** persiste en `cInfoProyecto.Codigo` (`<OptionalField>`); el diálogo lo carga y lo
  escribe. Se usa como prefijo del nombre de archivo propuesto; el ingeniero puede ajustarlo al guardar.
- **Índice de rigidez e IM** (desde 2026-12-04): `InformeEstadoMurosGraficos.Derivas(d, ps)` arma una imagen
  compuesta — panel superior **H/Tcr vs sDR_máx** (un marcador por dirección, líneas en 20 y 40 según los
  umbrales empíricos de la empresa `RIGIDEZ_FLEXIBLE`/`RIGIDEZ_RIGIDO`) + panel inferior con los perfiles
  de deriva **crudos** y sus límites: **1 %** elástico, **1/0.7 ≈ 1.43 %** agrietado por defecto, editables (el factor va en el
  límite, no en los valores). Las series que se dibujan dependen de los flags
  `cParametrosSismicos.IncluirDerivaElastica/Agrietada` que el ingeniero marca en la pestaña Derivas. El
  texto de "Densidad de muros" (`InformeEstadoMurosRedaccion.Densidad`) ahora muestra en la columna
  Resultado `X = x,xx % (IM = y,yyy %)`.

### Importador JSON (desde 2026-12-04) — plugin NSR-10 para ETABS
`ParametrosSismicosImportService.Leer(path)` parsea `*.nsr10.arco.json`
(schemaVersion **1.0 y 1.1**, `VERSIONES_SOPORTADAS`) con **`DataContractJsonSerializer`** del GAC
(no agrega paquetes). Decidido porque el facade net462 de `System.Text.Json` no exponía sus tipos al
compilador de VB en el pre-pass de WPF: `JsonSerializerOptions` no se veía (BC30002). DTOs decorados
con `<DataContract>` + `<DataMember(Name:="…")>` preservando las claves camelCase del plugin.
`FechaExport` queda como `String` (el serializer solo entiende el formato `/Date(…)/` de Microsoft) y
`FechaExportParsed` hace `DateTime.TryParse` con InvariantCulture. `Aplicar(ps, info, dto, sobrescribirTodo)`
emparejado con el checkbox Sí/No/Cancelar del diálogo: `sobrescribirTodo = False` llena solo los campos
que estén en 0 (preserva lo capturado a mano). Enums `[Enum].Parse(..., ignoreCase:=True)`.
- **v1.1** (desde 2026-12-07) agrega: `derivas.modoPreferido` + `modosDisponibles[]` + `derivas.elastico/fisurado.perfiles{Entrepiso|CentroMasa|Verticales|Tangente}` con `x/y` de puntos por piso
  (incluye `muroCriticoLabel` y `aplicaTangencial` cuando el modo es Tangente); `resumenes.elastico/fisurado`
  con Vs, Vdin, deriva/Q máxima por dirección, Δ top; `pDelta.elastico/fisurado` con tabla piso×dir
  (Q, veredicto, factorAmplificacion 1/(1-Q)). Se vuelcan a **snapshots satélite** en `cParametrosSismicos`:
  `PerfilDeriva_Elastico/Fisurado` (`cPerfilDerivaSnapshot` con `Dictionary(Of String, cPerfilDirXY)`),
  `Resumen_Elastico/Fisurado` (`cResumenSnapshotSismico`), `PDelta_Elastico/Fisurado` (`cPerfilPDelta`).
  Todas las clases satélite son `<Serializable>` (persisten en `.esm`); los campos nuevos en
  `cParametrosSismicos` son `<OptionalField>` (los `.esm` anteriores a 2026-12-07 siguen abriendo con
  Nothing). El veredicto P-Δ se guarda como `String` crudo del plugin y se expone via
  `cPuntoPDelta.VeredictoEnum()` → `eVeredictoPDelta` (Ok/Amplificar/Rediseñar/Desconocido).
- **Trampa VB**: `Property X() As T` es un property escalar (sin parámetros), no un array. Para que
  DCJS pueble el array de un JSON `"x": [...]` hay que declarar `Property X As T()` (paréntesis en el
  tipo, no en el nombre). Para fields es al revés: `Public X() As T` sí es array.
- **camelCase es obligatorio** en `DataMember(Name:="…")`. El plugin usa `JsonNamingPolicy.CamelCase`
  de System.Text.Json: baja el primer char de cada palabra PascalCase pero deja los underscores
  intactos. Por eso: `Aa`→`aa`, `R0`→`r0`, `H`→`h`, `Ct`→`ct`, `T_el_X`→`t_el_X`, `VsX_kN`→`vsX_kN`.
  Hasta 2026-12-07 los fixtures estaban escritos a mano en PascalCase y los DTOs los replicaban:
  los tests pasaban pero el JSON real del plugin dejaba `Aa/Av/Fa/Fv/R0/H/Ct/Cu/T_el_X/T_cr_X` en 0.
- **Sistema estructural** llega como `sistema.clave` con valores estables del plugin
  (`PORTICOS_CONCRETO` / `MUROS_CONCRETO` / `COMBINADO_CONCRETO`) que
  `ParametrosSismicosImportService.TryMapearSistemaEstructural` traduce a
  `eSistemaEstructural.Porticos / MCR / Combinado` y lo vuelca en `info.SistemaEstructural`.
  Claves nuevas del catálogo del plugin (p. ej. pórticos de acero) devuelven False — ARCO deja el
  default y el ingeniero lo elige a mano.
- Fixtures en `ARCO.Tests/Fixtures/`: `edificio_demo.nsr10.arco.json` (v1.0) y
  `edificio_demo_v11.nsr10.arco.json` (v1.1, con los 3 bloques nuevos). **9 tests** en
  `ParametrosSismicosImportTests` cubren mapeo completo, parcial, sobrescribir=False, versión no
  soportada, snapshots v1.1 y round-trip BinaryFormatter.

### Importador de refuerzo existente (desde 2026-12-05) — plugin de planos para ETABS
Formato **`arco-refuerzo/1.0`** (`schema.json`, fixture
`ARCO.Tests/Fixtures/refuerzo/E-0X_Refuerzo_ARCO.json`). El JSON empareja por
**`Story|Label`** los frames (vigas, `ObjectLabel` empieza por "B") y objetos
de columna (`Columna.Name_Elemento`, NO `Name_Label` — el usuario lo renombra)
que ARCO ya cargó de ETABS. **No modifica ETABS**; solo vuelca el refuerzo en
los objetos en memoria.

- **Servicio** `RefuerzoImportService` (`Funciones/RefuerzoImport*.vb`):
  `Leer` (`DataContractJsonSerializer` del GAC con `UseSimpleDictionaryFormat`,
  decorados con `<DataContract>` + `<DataMember(Name:="…")>`; DCJ ignora
  silenciosamente las claves JSON no declaradas — `fuente`, `convenciones`,
  `resumen`, `diametros_mm`, `origen_plano`, `conflictos`), `Emparejar`,
  `Aplicar`.
- **Ramas de columna** (decisión 2026-12-04): `ramas_largo → Num_Ramas_Largo`,
  `ramas_corto → Num_Ramas_Corto` **pero** si `B_Plano > H_Plano` en el tramo
  se giran para mantener la convención ARCO `B ≤ H` (bandera `RamasGiradas`).
- **Reglas de sobrescritura**: `match_quality = ambiguo` nunca escribe;
  `#9`/`#11` en columna se reportan como no importables y el resto sí se
  aplica; `Ref_Modificado = True` se respeta salvo override explícito.
- **Columnas: cotas y tramos sin dato** (2026-12-10). `Emparejar` hace tres pasadas:
  (1) `Story|Label`; (2) por **cotas**, cada extremo (Bottom/Top) por separado contra
  `tramo_plano` (el empalme del plano no coincide con los niveles de ETABS); (3)
  `CompletarConVecinos`: barras no leídas = tramo de **arriba** (si no hay, abajo); estribos y
  ramas = tramo de **abajo** (si no hay, arriba). Un tramo que el plano no trae solo se completa
  si queda entre dos con dato; no se extrapola. Las cotas salen de `modelo_origen.pisos`:
  `Tramo_Columna.Coordenadas` **no lo llena ningún flujo** (solo las pruebas).
- **Lo omitido se ve**: la vista previa de columnas lista también lo que excluyen los filtros
  (`MotivoExclusion`), y al aplicar se reportan los tramos que siguen sin barras.
- **El armado de un extremo de columna es una unidad**: se llena si está vacío o se reemplaza
  completo; no se mezclan calibres viejos y nuevos. (En vigas `FusionarBarras` sigue por calibre.)
- **Trazabilidad por elemento** (campos nuevos `<OptionalField>`): en `cFrame`
  `Ref_Modificado`, `NombrePlano_Rotulo`, `MatchQuality`, `Confianza`; en
  `Columna` `NombrePlano_Columna`, `MatchQuality`, `Confianza`. En `cFrame`
  `OnDeserialized` corre la heurística `YaTieneRefuerzoNoDefault` (barras
  longitudinales o estribos distintos del default 10/#3/2/0.10) para marcar
  `Ref_Modificado` en `.esm` viejos.
- **UI** (`Form_09/02_ImportarRefuerzo.vb`): resumen + grilla con decisión
  por elemento + filtros (`por_coordenadas`/`parcial`/confianza baja) +
  radio "Solo llenar vacíos" vs "Sobrescribir" + checkbox "Sobrescribir
  incluso lo editado". En columnas, panel extra con `B×H (plano)`, ramas
  del plano y ramas mapeadas con nota "(girado)" cuando aplica. Colores:
  gris omitir, amber `ambiguo`, amarillo giro/no-importable, azul suave
  `Ref_Modificado`. Botón "Exportar informe…" → XLSX con hojas Resumen,
  Vigas, Columnas, No_Emparejados (`RefuerzoImportExcelService`).
- **Entrada**: Form_09_Vigas → Opciones → "Cargar refuerzo (JSON)…";
  Form_02_PagColumnas → Importar → "Cargar refuerzo (JSON)…".

### Parámetros Sísmicos del Edificio (desde 2026-12-04)
`cParametrosSismicos` expandido con zonificación (Aa, Av, Fa, Fv, I), sistema (R₀, φa/p/r → derivado `R`),
altura `H`, periodo aproximado (Ct, α, Cu → derivados `Ta`, `CuTa`, `TDiseno(dir)`) y **periodos
analíticos elástico/agrietado por dirección** (`T_el_X/Y`, `T_cr_X/Y`). Flags `IncluirDerivaElastica`,
`IncluirDerivaAgrietada`. Todos nuevos son `<OptionalField>`. Se captura en
**`Form_ParametrosSismicosEdificio`** (Form_00 → Definir → "Parámetros Sísmicos del Edificio…") con
2 pestañas (Zonificación/sistema y Periodos). Sugerencias NSR-10: Ct/α por sistema estructural;
`Cu = 1.75 − 1.2·Av·Fv` acotado en [1.2, 1.75]; altura "Del modelo" = máx Z − mín Z de los muros.
Lo lee el Reporte Inicial (índice de rigidez) y será la base del espectro de diseño y del export JSON.


### Reporte Inicial de Muros: plantilla, contenido y figuras
Documento interno: **`docs/informe-estado-muros.md`** (marcadores, fuentes, criterios, criterios por confirmar).
**Formato** = `Resources/PlantillaInformeEstadoMuros.docx` (= `Prueba_Reporte.docx` con marcadores en vez del texto
de ejemplo; se regenera con `docs/plantillas/hacer_plantilla_informe_estado.py`). **Contenido** =
`InformeEstadoMurosDatos.Recopilar` → `InformeEstadoMurosRedaccion` → `InformeEstadoMurosGraficos` →
`InformeEstadoMurosService` (marcadores partidos en corridas, imágenes al ancho de la celda, viñetas repetidas).
No armar el informe "a mano" con los helpers del Reporte de Revisión: el ingeniero pidió el estilo de la plantilla.
- No necesita refuerzo. Derivas: pestaña **Derivas** del diálogo, editable; lo editado se guarda en
  `cMuros.PerfilDerivasInforme`. Respaldo: tabla de desplazamientos → Story Drifts; fisuradas × 0.7.
- **Densidad** = `MurosMacroService.ActualizarDensidades` (sección de base, área actual). Antes quedaba en 0 si el
  área se escribía después de Calcular. `LeerNumero` acepta punto o coma.
- `MuroService.CalcularGeometriaMuros` incluía el origen (0,0) en la envolvente → BL/BT mal (corregido).
- **Figuras** (`InformeEstadoMurosGraficos`, todas desde `DatosInformeEstado`; ya no usa las plantas de MuroService):
  dibujadas al **tamaño final a 200 ppp** (`DPI`, `ANCHO_CELDA_CM` 10.4, `ANCHO_PAGINA_CM` 17.5) y el PNG lleva esa
  resolución: `ColocarImagenes` lo inserta a su tamaño físico (solo reduce si no cabe). Franklin Gothic; X azul / Y
  naranja; espesores con **color fijo por espesor** (`ColorEspesor`, verdes, compara a 1 cm). En MS Chart:
  `IsLabelAutoFit = False` (si no encoge la letra) y `Png` dibuja con cultura es-CO (coma decimal). Barras horizontales
  no admiten serie Point en la misma área ni rótulo en `StripLine` (queda vertical): referencias en la leyenda.
  ALR: resumen (≤ 15 protagónicos) en la celda + `{Grafico_ALR_Todos}` en anexos (Figura 5). Derivas avisan salto en
  el último nivel (`SaltoEnUltimoNivel`, > 1.3 × el inferior). Plantilla: filas `cantSplit`, anexo nuevo `keepNext`.
- **Trampa VB:** los miembros de un `Module` son globales; una función `N` chocó con todas las variables
  `n` del proyecto. Para helpers con nombres cortos usar `NotInheritable Class` + `Shared`.

### Muros protagónicos, condiciones del proyecto y torsión (desde 2026-12-10)
- **Protagónicos:** única ruta `MurosMacroService.ActualizarProtagonicos(cm)`. Por dirección, de mayor a menor %Vb:
  acumular ≥ 40 %, seguir hasta el primer salto (≤ 75 % del anterior), parar al llegar a 80 %. Los tres valores
  (`cMuros.Opt_Prot_Minimo/Maximo/Salto`) son **del proyecto**, no una regla estricta.
- **Ajuste a mano** (`cMuros.Prot_Incluidos/Excluidos`, por `Muro.Name`) manda sobre la regla y sobrevive a Calcular.
  Se elige con clic en `Form_Muros_Protagonicos` (Muros o Resultados → Ver → "Muros protagónicos…", y el diálogo del
  Reporte Inicial). `SeleccionProtagonicos` es un **borrador**: nada cambia hasta Aplicar. No escribir `TipoMuro` por fuera.
- **Límites de ALR** del proyecto: `MurosFichaService.LimitesALR.De(cm)` (20 / 25 / 35 %). No usar las constantes `*_DEF`
  para decidir: son el valor de la empresa cuando el `.esm` no trae nada. Se editan en Parámetros de diseño → bloque 4.
- **Torsión:** `MurosTorsionService.PorPiso` = Δmáx/Δprom de la tabla Max Over Avg (1.2 / 1.4, Tabla A.3-6). Es relación de
  **derivas**, no de desplazamientos, y solo con sismo en la dirección. BL/BT no concluye torsión: describe, y advierte ≥ 3.5.
- **Densidad:** sin umbral, informativa (decisión del ingeniero).
- **Límite de deriva** del proyecto: `MurosAlturaService.LimitesDeriva.De(cm)` (elástico 1 %; agrietado = elástico/0.7 si
  `Opt_Deriva_Limite_Fis` = 0; sustento en texto). Se edita en Reporte Inicial → Derivas y lo leen el reporte y el dashboard.
  No decidir con `DERIVA_LIMITE`. En la figura, la leyenda solo lleva los perfiles y tiene posición fija; límites, zonas de
  rigidez y H/Tcr se rotulan en su sitio (la leyenda automática de MS Chart crecía y tapaba el eje X).
- **Perfil de derivas del Reporte Inicial:** `PerfilesDeriva.Elegido(cm, ps)` (`InformeEstadoMurosDerivas.vb`): el elegido en la pestaña
  Derivas (`cMuros.Opt_Deriva_Perfil`) › `ModoDerivaPreferido` del plugin › tabla de ETABS. Los modos del plugin (Tangente, Entrepiso,
  CentroMasa, Verticales) traen elástico y fisurado; `Puntos` deja **una fila por piso** (Entrepiso las trae repetidas: la mayor).
  El dashboard de Derivas sigue leyendo la tabla de ETABS. Las casillas elástico/agrietado valen para figura, texto **y** veredicto.
- **Texto de espesores:** por muro (`EspesoresGrupo.Patrones`), no por grupo: un muro más delgado desde la base no es una "reducción".
  Las recomendaciones dicen qué hacer y dónde (`RecomendacionDerivas`), no repiten las observaciones.

### Macroparámetros (`MurosMacroService`)
- **Pisos:** `MurosMacroService.NumeroPisos` (pisos distintos con muros).
  `proyecto.Info.NPisos` **no se asigna en ningún lado**: no lo uses. Hasta
  2026-11-27 la gráfica tw-altura lo fijaba en 20 y el IM salía ÷0 o ÷20.
- **Cortante sísmico por muro (Vmax_S):** combinaciones de la fase "Sísmicas"
  (`ListA_Combinaciones_Sismo`) con sismo principal en la dirección del muro; si
  no hay, las de c. Antes se adivinaba una combinación por los 3 primeros caracteres.
- **% Vbasal geométrico = t·Lw² / Σ(t·Lw²) — criterio de la empresa** (confirmado
  2026-11-27). No "corregirlo" a t·Lw³ (flexión) ni a t·Lw (cortante).
- Densidad = ΣAg / `Info.Area` (Información General); IM = densidad / pisos.
  Con área 0 queda en 0 y se avisa en el log.

### Export de análisis (correlación σ ↔ deformaciones)
`MurosExportBaseService` (`Formularios/06_Muros/MurosExportBaseService.vb`, desde 2026-12-07):
**una fila por extremo I/D** de la sección de base de cada muro calculado, para análisis
estadístico externo (base de datos del ingeniero / regresión en pandas/SQL). Decisión del
ingeniero: **dos tripletas P/M/V por fila** — la del combo que gobierna c (deformaciones,
C.21.9.6.2, filtrado por dirección) y la del combo que gobierna σ en ese extremo (esfuerzos,
C.21.9.6.3, todas las combos de diseño). Mezclar una envolvente única para todo pierde la
correlación σ↔combo que la regresión está buscando. Reutiliza `MuroCService.DetalleAuditoria`:
no duplica la lógica de c ni σ. Columnas de ratios `Ratio_C_Clim` y `Ratio_Sigma_020fc` son
los x/y candidatos para ver si los dos criterios normativos coinciden o son complementarios
en la tipología del proyecto. Entrada: Resultados → Herramientas → "Exportar base de muros
(análisis)…". Sólo lectura: no muta el `.esm`. Tests: `MurosExportBaseServiceTests` (7 casos,
cubren filtros, encabezados, ratios y round-trip XLSX).

### Resultados de muros: menú y planta
Barra de `Form_06_01_ResultadosMuros` (armada en `OrganizarMenu`, no en el Designer): **Ver** (planta,
dashboard, auditoría EB) · **Reportes** (Excel resumen/completo, resumen por muro, ejecutivo, informe de
estado) · **Herramientas** (laboratorio EB) · "Solo no cumplen" a la derecha.
`Form_Planta_Muros`, panel derecho: alzado con **barras horizontales** por piso de Flexo (definitivo),
Cortante y EB (Ash); semáforo de C/D, línea en `UMBRAL_CD`, ▲/▼ si el índice cambia ≥ 30 % respecto al
piso de abajo (`SALTO_RELATIVO`), contorno en el mínimo de cada columna; EB "no req." ≠ sin dato.
Clic en un piso → la planta muestra ese piso.
**Elementos de borde en planta** (casilla "Elementos de borde", `MurosEBPlantaService`): por extremo I/D, relleno = especial,
rayado = no especial, borde verde/ámbar/rojo = cumple / Ash insuficiente / corto o sin colocar, contorno discontinuo = largo
requerido. I es el extremo **negativo** del eje local (ARCO: M3 > 0 comprime D); en planta se ubica con `Muro.AxisAngle`
(se guarda al importar Pier Section Properties; .esm viejo = NaN → se supone 0°/90°, I en la coordenada menor).
**Índice de EB (C/D) = mín(Ash col/req, L col/L req)** del peor extremo (`MurosEBPlantaService.IndiceSeccion`): lo usan la
planta, el alzado y el mapa de calor. Un EB requerido sin colocar con L req calculado da 0, no "sin dato".
Botón "Laboratorio EB…" (y el menú de Resultados) abre el laboratorio con el muro elegido (`Form_LaboratorioEB.Abrir(..., muroLabel)`).
**Auditoría EB no modal**: una sola ventana, sigue a `Combo_Elementos` (`MostrarMuro`, acepta Name o Label; antes
Resultados pasaba el Label y la auditoría buscaba el Name, así que abría en el primer muro).
**Excel de Resultados con ClosedXML** (`MurosResultadosExcelService`, sin Interop): decide el factor **definitivo** de flexo
(ρcol/ρreq y C/D del DI a la vista), LV contra LV (antes el "Chequeo LV" miraba el LH), sección de base = menor
`Coor_Z_Bot` (antes la de menor `Altura` de piso), solo muros calculados, cancelar el diálogo no falla.

**LV requerido por demanda** (desde 2026-12-10, `cMuros.Opt_LV_Reporte_Demanda`): Parámetros de diseño → criterio
**Deformaciones** pregunta (Sí/No) si el LV requerido es máx(Lw, Mu/4Vu) de la base (`MuroCService.LvPorDemanda`, la misma
del mínimo prescriptivo) en vez de la suma de pisos que requieren. **Aplica a todas las salidas** (decisión del ingeniero):
Resultados, auditoría EB y su Excel, resumen Excel, base de análisis (columna `LV_Criterio`) y `.docx` de revisión. Toda vista
lee `MuroCService.LvReqDeformaciones / LvReqEsfuerzos / LvRequerido / CumpleLv` con `cMuros.LvReportePorDemanda()`; **no leer
`LV_EB_*_Req_*` directamente**. `CumpleLv` usa `UMBRAL_CD`: antes pantalla, auditoría y `.docx` exigían 1.0 y el Excel 0.90.
En `Form_Muros_Opciones` cada grupo de RadioButton va en su propio `Panel`: hasta esa fecha compartían el GroupBox,
marcar la sección desmarcaba el criterio y OK guardaba siempre "Ambos".

`MurosAlturaService` (sin UI, `MurosAlturaServiceTests`) es la única definición de "salto" e índice EB en
altura. La usan el alzado y dos vistas del **Dashboard**: **Índices en altura** (mapa de calor muro × piso,
muros X luego Y en orden natural; el salto se mide contra el piso de abajo **del mismo muro con dato**) y
**Derivas** (Δu/h por piso de la tabla de desplazamientos guardada, envolvente o por caso; el piso más bajo
de la tabla descansa en u = 0; Story Drifts solo de respaldo; límite 1 % de A.6.4.1). Valores de ETABS
**sin amplificar**: si el caso no está escalado para derivas, la gráfica no lo corrige.

### Dashboard: Ficha del edificio y Mapa ALR–cortante (`MurosFichaService`)
Vistas iniciales de `Form_Graficos_Muros`. Todo se lee en la **sección de base** de
cada muro (menor `Coor_Z_Bot`).
- Mapa: x = ALR dinámico (si no hay, el gravitacional), y = v/√f'c = Vu/(Acv·√f'c),
  color por hw/lw (≤ 1.5 / 1.5–2 / ≥ 2, los límites de αc en C.21.9.4.1). Líneas de
  referencia: ALR 0.20 y 0.35; v/√f'c 0.083 (cuantías mínimas reducidas), 0.17 (αc)
  y 0.62 = 0.75·0.83 (tope de Vn).
- **`Muro.Hw` = altura real** (máx Z superior − mín Z inferior) y `Ar = Hw/Lw`, siempre
  vía `MurosMacroService.ActualizarAlturaYEsbeltez`. Lo llaman las dos importaciones y
  `Obtencion_Macroparametros`, que corrige los .esm viejos. Hasta 2026-11-27 Hw era la
  **cota** superior absoluta, y como Hw entra en δu/hw de c_lim (`EB_C`) y en el LV
  mínimo, con la base en cota positiva c_lim salía no conservador.
- Las tablas de ETABS se exportan **siempre en metros** (confirmado 2026-11-27). Hasta
  esa fecha el menú "Secciones de muros" dividía tw y Lw por 1000.

### Vu en muros
Se calcula en `Obtencion_Macroparametros()` usando `ListA_Combinaciones_Design`:
```vb
sec.Vu = combsD.Max(Function(c) Math.Abs(c.V2))
```

---

## Módulo de Vigas

### Servicios (`Formularios/09_Vigas/`)
- `VigaService.vb`: GenerarVigas, OrdenarFramesViga, CalcularEnvolventesVigas, DesignVigas, AsignarRefuerzoTransversalAutomatico, CalcularCortantePlastico
- `DiagramaService.vb`: diagramas y planta interactiva
- `GeometryService.vb`: geometría de frames

### Formulario (`Form_09_Vigas.vb`)
Tablas: Tabla_Demandas, Ref_Superior, Ref_Inferior, Ref_Transversal, Tabla_Resultados_Flexion, Tabla_Resultados_Cortante.

### Fórmulas clave (NSR-10)
- ρ_min = máx(1.4/fy, 0.25·√fc/fy)
- Vc = 0.17·√fc·b·d·1000 [kN]
- Vs = Av·fy·d/s/1000 [kN]
- φVn = 0.75·(Vc+Vs)

### Refuerzo transversal automático
- Zonas Izq/Der: barra #3, sep = d/4, numEstribos = ⌈2H/(d/4)⌉
- Zona Centro: barra #3, 2 ramas, sep = d/2

### Cortante Plástico (NSR-10 C.21.5.4)
- fy_dis = fy × fy_factor (1.0 DMO, 1.25 DES)
- Ve_A = (Mn_neg_izq + Mn_pos_der) / Ln

---

## Módulo de Pilas

### FZ positivo = COMPRESIÓN
Convenio de todo el módulo, y no es accidental: al leer `Pier Forces` se
**invierte** el P de ETABS para que coincida con `Joint Reactions`
(`Funciones_00_Varias`). De ahí que `ObtenerFZMaximoPorElemento` se use con
`buscarMin:=False` para compresión y `buscarMin:=True` para tracción.

### Los cinco chequeos de esfuerzos
Chequeos 1 a 4 = **límite de compresión en el concreto** (0.25·fc·Ag servicio
estático, 0.33 servicio dinámico, 0.35 último), contra `Max(FZ)`.
Chequeo 5 = **tracción**, φ·fy·As / |Pu_T| con φ = 0.90, contra `Min(FZ)` — y
**solo aplica si ese mínimo es negativo**.

Viven en `PilaService`: `ChequeoCompresion`, `ChequeoTraccion`,
`MinChequeoEsfuerzos`, `CumpleEsfuerzos`. No recalcularlos en los formularios.

**Sentinela: C/D = 0 significa "no aplica", no "no cumple".** Es la convención
que ya leían el dashboard (`Form_Graficos_Pilas`, tooltip solo si > 0) y el
reporte de revisión (`Where v > 0`). En las grillas se escribe con
`ReporteGridHelpers.AsignarCD(..., guionSinDato:=True)`, que pinta "—".
`MinChequeoEsfuerzos` redondea a 2 decimales **a propósito**: el veredicto debe
coincidir con lo que muestra la tabla, y un C/D que se imprime 0.90 vale
0.8999999 como `Single`.

Hasta 2026-10-05 el Chequeo 5 dividía por el valor **con signo**: con tracción
real salía negativo (rojo siempre, con cualquier cantidad de acero) y sin
combinaciones de tracción salía `Infinity` (verde, y ClosedXML abortaba la
exportación con "Value can't be NaN or infinity"). Cubierto por
`ARCO.Tests/PilaServiceTests.vb`.

### Cálculo único y combinaciones por familias (desde 2026-12-17)
- `PilaService.CalcularPila(e, reacciones, familias, ParametrosCalculoPila)` = todo lo que hace "Calcular". Lo usan el módulo
  de Pilas y el de Pilotes; no repetir chequeos en otro lado (`PilotesPilasTests` exige el mismo resultado en los dos).
- **Mu = √(MX² + MY²)** (antes máx de los dos). El axial del cortante va con su signo (compresión > 0; antes la
  compresión reducía Vc); tracción con C.11-8. **Vu = √(V2² + V3²)** (antes máx); un solo veredicto, `Check_V3` repite `Check_V2`.
- `FamiliasCombinaciones` (servicio / diseño × gravitacional / sísmica + tracción), propuestas por los coeficientes del
  nombre en `CombinacionesFamiliasService` y validadas en `FamiliasCombinacionesDialog.Pedir`, que comparten los dos módulos.
- **Pila hueca:** `DiametroInterior` es la única definición del hueco. Cortante con Ag del anillo y bw = 2t; el DI descuenta el hueco
  (`DI_Circular10(..., Dint)`, 0 = maciza, idéntico a antes). Espesor ≤ 0 o ≥ D/2: Calcular avisa y no sigue.

---

## Módulo de Pilotes (14, WPF/MVVM)

- **Servicio contra el suelo (Qc, Qt, Qlat), diseño contra la resistencia.** Única selección: `PiloteService.SeleccionCombos`. Sin
  familias clasificadas se usa `ListA_Combinaciones_Design` para todo, como antes de 2026-12-17.
- **Refuerzo** en `TipoPilote` (f'c, fy, barras, recubrimiento al centro, transversal, espiral). `RefuerzoPorDefinir` = True en tipos
  nuevos y en `.esm` viejos: no hay chequeo estructural del pilote y el apoyo queda **Pendiente** (`Dado.MotivoPendiente`).
- **Estados** (`PiloteVeredictoService.Estado`): Cumple / No cumple / Pendiente / Sin asignar. Si algo falla, No cumple manda.
- **Pila directa:** `Dado.NombreTipoPila` (opción "Pila · X" de la columna Cimentación), sin dado. `PiloteService.DadoDeCalculo` da
  un dado virtual de un pilote; para saber si hay cimentación usar `TieneCimentacion()`, **no** `NombreTipoDado`.
- **Flexo del pilote:** `PiloteService.CalcularCDDemandas` es la única definición del C/D por combinación (corte horizontal, recta
  diagonal, decide el menor, como en Pilas); la usan el veredicto y la pestaña "Pilote (flexo-comp)" (`DadoDetalleWindow.DI.vb`). Sin
  momento (dado rígido) queda la axial φPn,max / Pu, que en el veredicto ya cuenta como "Compresión estructural". Hasta 2026-12-17
  el pilote solo miraba el corte horizontal. Con `EsPila()` el diagrama usa f'c entero, igual que `Elemento_Pila.fc`.
- **Momento por pilote** (`MomentoPorPilote`): un solo pilote toma todo (incluido P·e); en grupo, β_M·ΣM/n. La flexo recorre todas
  las combinaciones de diseño.
- **Proyectos viejos (Pilas y Pilotes):** ARCO **no recalcula solo**; advierte y el usuario ejecuta (decisión del ingeniero).
  `VersionCalculo` guardada < `PilaService/PiloteService.VERSION_CALCULO` + resultados = `ResultadosDesactualizados()`: aviso al abrir
  (Pilas), franja (Pilotes) y confirmación al exportar. Subir la constante cuando un cambio de criterio altere resultados.
- **Refuerzo del dado:** base (`NumBarras_*`) + adicional (`NumBarrasAd_*`) por cara y lado. Todo chequeo, dibujo y reporte lee
  `TipoDado.AsTotal / GruposBarras / TextoRefuerzo(superior, lado)`; no sumar los campos a mano. Las barras "X" se reparten a lo
  largo de X (paralelas a Y): el tensor X usa lado "Y".
- **Nodo superior del dado (columna):** siempre se calculan dos criterios (`ComparacionNodoSuperior`): solo columna (φ 0.75) y
  confinado √(A2/A1) ≤ 2 con φ 0.65 (C.10.14). Al veredicto entra el de `cPilotes.NodoSuperiorSinConfinar` (por defecto, confinado).
  La demanda sigue siendo ΣPu máx de los pilotes y el chequeo de puntales no cambió (decisión del ingeniero, 2026-12-17); el área
  del puntal usa el espesor del dado como ancho: se le advirtió que no es conservador.
- **Colores:** ARCO no carga el tema en `Application`; un convertidor que busque brochas ahí no las encuentra (el semáforo
  de C/D salía siempre gris hasta 2026-12-17).

---

## Módulo de Zapatas

### Servicio (`Funciones/ZapataService.vb`)
Toda la lógica que no es UI vive aquí y está cubierta por pruebas:
- `AlfaS(tipo)` / `PerimetroCritico(b, h, d, tipo)` / `CapacidadPunzonamiento(...)`
- `AnalizarMalla(...)` — ángulo, vano, banda y alcance de la malla de apoyos
- `ClasificarApoyos(zapatas, [malla], ...)` — propone el tipo por posición en planta
- `UbicarZapatas(zapatas, joints)` / `DetectarSuperpuestas(...)` — X,Y de cada apoyo
- `FactoresPorCombinacion(z)` / `Resumir(z)` — las relaciones C/D y cuál gobierna
- `ArmarRefuerzoInferior` / `ActualizarCuantiasColocadas` / `CalcularZapata` / `ResumenCalculoZapata` —
  el cálculo del botón Calcular (antes 321 líneas en `Form_07_Pag_Zapatas.Button1_Click`, hoy 112 de UI).
  `ResumenCalculoZapata.Acumular` es copia del original y está cruzada contra él (`ZapataCalculoTests`).

### Cuantía colocada ρ_L1 / ρ_L2 (desde 2026-11-28)
Se recalcula en **Calcular** con lo que hay en la tabla, con el **ancho del reparto**:
ρ_L1 = As(barras L1, repartidas en L_h)/(L_h·d), ρ_L2 = As(barras L2)/(L_b·d), igual que el
ancho del Mu que resisten. Antes solo se fijaba al generar (el refuerzo editado no llegaba a
la flexión) y con los anchos cruzados (solo daba igual en cuadradas).
**No tocar:** la ρ requerida usa `hd = h − 0.075` con h = lado del pedestal. El ingeniero lo
confirmó como intencional (2026-11-28).

### Tipo de apoyo — NO es opcional
`eTipoApoyoZapata` (Central / Medianera / Esquinera) gobierna **alfa_s** y el
**perímetro crítico b0** de NSR-10 C.11.11:

| Tipo | alfa_s | b0 | φVc del caso de referencia* |
|------|--------|----|------------------------------|
| Central | 40 | `2(h+b) + 4d` | 1735 kN (100 %) |
| Medianera | 30 | `(h+d) + 2(b+d/2)` | 1072 kN (62 %) |
| Esquinera | 20 | `(b+d/2) + (h+d/2)` | 638 kN (37 %) |

\* zapata 2.00×2.00, pedestal 0.40×0.40, d = 0.45 m, fc = 21 MPa.

### Cómo se cataloga el apoyo: LADOS LIBRES
`ClasificarApoyos` cuenta en cuántas de las cuatro direcciones de la malla
**no** hay otro apoyo más allá:

| Lados libres | Qué es | Tipo |
|---|---|---|
| 0 | interior | Central |
| 1 | borde | Medianera |
| 2 o más | esquina, o apoyo aislado | Esquinera |

Dos lados libres **opuestos** (una sola línea de columnas, el brazo de una L de
una columna de ancho) no es ninguno de los tres casos de C.11.11; queda como
esquinera, que es el lado seguro. Se corrige en la columna "Tipo de apoyo" de
`Tabla_Elementos`, y **`TipoApoyoManual = True` blinda la corrección:
`ClasificarApoyos` no la pisa.**

#### La búsqueda va en el marco de la malla, no en X,Y globales
`AnalizarMalla` mide primero la planta y devuelve un `MallaInfo`
(ángulo, coherencia, vano típico, banda, alcance) que se registra en el log y se
muestra al clasificar. Tres cosas que no son obvias:

- **El ángulo se mide de la nube de apoyos**, por el segmento de cada apoyo a su
  vecino más cercano, promediado módulo 90°. Los ejes `X`/`Y` de ETABS **no
  sirven**: solo traen una `Ordinate` en el sistema de ejes de ETABS, que puede
  estar rotado respecto al global. Solo los de tipo `G` (General Cartesian)
  traen `X1,Y1,X2,Y2`, y se usan **solo** cuando la nube no define dirección
  (`Coherencia < COHERENCIA_MINIMA` = 0.5), porque un eje `G` puede ser una
  rampa o una diagonal de fachada. Precedencia: forzado → nube → ejes → global.
- **Banda y alcance son dos escalas distintas, a propósito.** La *banda* (cuánto
  desalineamiento se admite para seguir siendo de la misma fila) sale de la
  distancia al vecino más cercano × 0.5: una columna corrida dentro de su vano
  no la mueve. El *alcance* (hasta dónde se busca vecino) sale del **vano** — la
  separación entre ejes consecutivos de apoyos — × 1.5. No puede salir de la
  distancia al vecino: con filas a 3 m y vanos de 9 m, el alcance quedaría en
  4.5 m y los interiores de esos vanos saldrían como de borde.
- **Un hueco de más de `VANO_ATIPICO` (4) veces el vano típico no es un vano**,
  es otro bloque. Si contara, el alcance se estiraría hasta un apoyo suelto a
  50 m y volvería a tapar el borde.

Hasta 2026-10-05 la búsqueda era sobre los ejes globales con 0.30 m fijos de
tolerancia. Dos consecuencias: un edificio **girado** respecto al origen de ETABS
salía entero como esquineras (φVc al 37 %), y un apoyo suelto a 50 m, por estar
alineado, **ascendía a Central** una zapata de borde — ese error sí era del lado
no conservador. Cubierto por `ARCO.Tests/ZapataMallaTests.vb`.

#### Lo que ninguna heurística resuelve
El perímetro abierto de C.11.11 depende de hasta dónde llega **el concreto de la
zapata** (lindero, junta de dilatación, voladizo), no de si hay columnas
alrededor. Una zapata puede tener vecinas en las cuatro direcciones y estar
vaciada contra el lindero. Para eso está la corrección a mano.

### g1..g8, gf, ga, gi, ge son PRESIONES, no factores
Están en **kN/m²**: presión de contacto en las esquinas de la zapata (g1..g4),
en el perímetro de punzonamiento (g5..g8) y en las secciones críticas de
cortante (`*_C`, a d de la cara) y flexión (`*_F`, en la cara del pedestal).

Nunca pasarlas por `ReporteHelpers.EscribirFactor` ni `AsignarCD`: esos recortan
en 9.99 y aplican el semáforo de C/D. Usar `EscribirValor` / `AsignarValor`.
Una presión negativa es **tracción** bajo la zapata — hay que verla, no ocultarla.

### Hojas ETABS
`Joint Reactions` (obligatoria) + nodos y ejes (opcionales, pero sin ellas no hay
planta ni clasificación automática). Ver `Form_AyudaImportacion`, módulo "Zapatas".

### Etiqueta de nodo: `Object Label`, NO `Element Name`
En la hoja de nodos de E23 son dos columnas distintas y `cJoint` guarda las dos:

| Campo de `cJoint` | Columna E23 | Quién la referencia |
|---|---|---|
| `ObjectLabel` | `Object Label` | **`Joint Reactions`** (columna `Label`) → zapatas y pilas |
| `ElementLabel` | `Element Name` | `Objects and Elements - Frames` → vigas y nervios |

En modelos simples las dos numeraciones corren parejas y confundirlas no se
nota. En cuanto divergen (nodos agregados o borrados, mallado), unas pocas
zapatas toman la coordenada de **otro** nodo y en la planta aparecen encima de
sus vecinas — el síntoma con el que se encontró, el 2026-10-05, que
`Form_07_Pag_Zapatas` emparejaba contra `ElementLabel`.

Una etiqueta **se repite en cada piso**: hay que quedarse con el nodo de
**menor Z** (el de cimentación). `ZapataService.UbicarZapatas` /
`IndexarJointsDeCimentacion` lo hacen, y `Funciones_00_Varias` ya lo hacía para
Pilas con sus diccionarios `byLabel` / `byElem`.

Dos apoyos no pueden compartir coordenada: `DetectarSuperpuestas` lo avisa al
generar los elementos y lo deja en el log. **Reubicar sin regenerar** está en el
menú Ver → "Reubicar y reclasificar apoyos": generar los elementos reconstruye
`Tipos` y borra geometría, refuerzo y grupos.

`DataTableToJoints` tolera E17 (`Joint Coordinates`: `Label`, `Unique Name`,
`X/Y/Z`, sin `Object Type`). Antes filtraba por `Object Type = "Joint"` sin
comprobar que la columna existiera, así que **para E17 devolvía lista vacía** y
no había planta ni clasificación.

---

## Módulo de Nervios: Reporte de Revisión (desde 2026-12-03)

`Form_Reporte_Resumen_Nervios`: Revisión Flexión · Revisión Cortante · **Resumen Completo** (una fila
por nervio: C/D M-/M+/V mín, "Gobierna" = tramo y chequeo con el menor C/D, estados). Toda la decisión
vive en `NervioReporteService` (grilla y Excel leen lo mismo; `NervioReporteServiceTests`).
- C/D por zona: **NaN = no aplica** (sentinela 99 = Mu/Vu ≈ 0, o φVn sin calcular) → "—";
  **0 = demanda sin refuerzo → no cumple** (antes salía "—" y el tramo pasaba).
- Estado del nervio: Revisar (algo falla, tiene prioridad) › Pendiente (tramos sin calcular o sin
  cortante) › OK. Nervios sin ningún tramo calculado no se listan.
- `fn.Cumple` = `NervioService.CumpleTramo` (antes 0.9 fijo en dos copias, no `UMBRAL_CD`).

## Módulos menores: Escaleras, MNE, Vigas de Fundación (servicios desde 2026-11-28)

- `EscaleraService` (04): cargas, diagramas, temperatura, flexión, cortante, deflexiones y
  doble refuerzo. El formulario asigna los campos de `Proyecto` **antes** de llamar
  (el servicio los lee de ahí) y conserva el orden: los `SelectedIndex` de los combos entre
  pasos disparan eventos. En `EvaluarDobleRefuerzo` un área **−1** = "sin barra elegida".
- `MNEService` (05): `EspesorEfectivo` y `Calcular`. **Un solo cálculo**: hasta 2026-11-28
  el cambio de barra (`C_Refuerzo`) recalculaba con OTRAS fórmulas (d = B_Efec, voladizo sin
  inyectar, antepechos hasta 1.7 m) y pisaba el de Calcular según el estado del combo: el
  1.er y el 2.º Calcular daban distinto. El ingeniero confirmó las de Calcular:
  **d = B/2, Mu = Fp·hw/8 y Vu = Fp/2 siempre (también sin inyectar), antepechos 0.6–2.0 m.**
  La barra solo cambia la separación.
- `VigaFundacionService.CalcularViga` (08): traslado literal; umbral = `UMBRAL_CD`.

Equivalencia de los tres verificada contra el `.exe` de `f21379d` (140 casos, bit a bit).
Cubiertos por `ARCO.Tests/ServiciosModulosMenoresTests.vb`.

## Infraestructura transversal

### Logger (`Funciones/Logger.vb`)
**Las firmas reales llevan contexto. No aceptan un solo string:**
```vb
Logger.Info(contexto As String, mensaje As String)
Logger.Warning(contexto As String, mensaje As String)
Logger.Error(ex As Exception, contexto As String, Optional detalleExtra As String = "")
Logger.Critical(ex As Exception, contexto As String, mensajeUsuario As String)
```
`Error` recibe la **excepción** primero, no un mensaje. `Critical` además
muestra un MessageBox al usuario. Ejemplo:
```vb
Catch ex As Exception
    Logger.Error(ex, "Form_09_Vigas.RedibujarPlanta", nombreViga)
End Try
```
Escribe a Debug.Print y a archivo en `[AppDir]\Logs\ARCO_yyyy-MM-dd.log`. Thread-safe con SyncLock.

### Excel Interop — patrón obligatorio
```vb
Dim xlApp As Excel.Application = Nothing
Try
    xlApp = New Excel.Application()
    ' ... trabajo ...
Catch ex As Exception
    Logger.Error(ex.Message)
Finally
    If xlApp IsNot Nothing Then
        xlApp.Quit()
        Marshal.ReleaseComObject(xlApp)
        GC.Collect()
    End If
End Try
```
Siempre usar `Imports System.Runtime.InteropServices`.

### BinaryFormatter — compatibilidad
Al agregar campos nuevos a clases serializadas usar `<OptionalField>` + `<OnDeserialized>` para inicializar nulls. Esto evita errores al abrir proyectos guardados con versiones anteriores.

### Form_AyudaImportacion
Acceso desde el menú "? Tablas ETABS" en cada módulo. Muestra qué hojas ETABS necesita cada módulo y sus nombres en E17/E23.

---

## Auditoría de calidad — completada

- **TryParse/FormatException**: ✅ Todos los subs de cálculo protegidos con Try/Catch FormatException + Catch Exception.
  - Form_03_Losas: Button2_Click ✅
  - Form_04_Escaleras: Button2_Click ✅
  - Form_05_MurosNoEstructurales: Button2_Click ✅
  - Form_06_PagMuros: Button2_Click — Try estaba comentado, corregido (jul 2026) ✅
- **Nomenclatura inconsistente**: baja prioridad.

---

## Palabras reservadas VB.NET — errores frecuentes

- `step` es palabra reservada. Usar `stepVal` o similar.
- VB **no distingue mayúsculas**: `nExt` ES `Next` (BC30183) y `eS` choca con un
  parámetro `Es` (módulo de elasticidad, BC30734). Ojo con abreviaturas cortas.
- Los enums son tipos, no strings: `eNumeradores.eDireccion.Y`, no `"Y"`.
- `RefuerzoSimple` tiene `.Coordenada_X` y `.Coordenada_Y`, no `.X` o `.Y`.

---

## Infraestructura de UI compartida (`Formularios/Complementos/`)

Tres clases reutilizables. Usarlas antes de escribir una nueva.

### `GraficosResumen.vb` — dashboards de gráficas
Paleta ARCO, `CrearChart`, `EstilarGrafico`, `ExportarImagen`, panel lateral de
botones, y tres constructores de gráfico: `DibujarBarrasCD` (semáforo C/D con
línea de umbral), `DibujarBarrasLimiteSuperior` (ALR, menor es mejor) y
`DibujarBarrasCategorias` (conteos).

Convención: **`ItemCD.Valor < 0` = "sin cálculo"** y el elemento se **omite** del
gráfico — nunca una barra en cero, que se leería como "no cumple".

Los cinco módulos ya tienen su dashboard: `Form_Graficos` (Columnas),
`Form_Graficos_Pilas`, `Form_Graficos_Muros`, `Form_Graficos_Vigas` y
`Form_Graficos_Nervios`. Vigas y Nervios además filtran por piso.

### `PilaVerticalAdaptable.vb` — el formulario se adapta a la pantalla
Los formularios se diseñaron a 1920×1080+ y en pantallas más bajas el contenido
quedaba **fuera de alcance, sin scroll**. Reparte la altura de un contenedor
entre controles apilados, en tres modos (crece / interpola / mínimo + AutoScroll),
o en partes iguales con `RepartoEquitativo`.

**Trampa crítica:** `Form_Load` corre **antes** de que el formulario se muestre, y
ahí una `TabPage` todavía reporta su tamaño de **diseño** (p. ej. 917 en vez de
594). Repartir sobre ese número deja bloques fuera de la vista, y peor: la tabla
cree que su contenido le cabe y **no saca barra de desplazamiento**. Por eso la
pila se engancha al `SizeChanged` de su contenedor. Cualquier código de layout que
lea `ClientSize` en el `Load` tiene este mismo problema.

`AjustarAPantallaConScroll(Me)` es el ajuste mínimo para formularios cuya maqueta
no es adaptable (los 10 restantes lo usan). Ojo: `AutoScroll` en el **formulario**
no sirve si hay un `TabControl`/`Panel` con `Dock = Fill` colgando de él — hay que
activarlo en los contenedores internos, que es lo que hace
`HabilitarScrollEnContenedores`.

### `ChromeSeguro.vb` — mouse con rueda horizontal
`WindowChrome` hace `lParam.ToInt32` en WM_NCHITTEST y lanza OverflowException con algunos mouse. `ChromeSeguro.Activar()` (al iniciar)
protege todas las ventanas WPF. En un `WndProc` propio usar `ChromeSeguro.DeltaRueda(m.WParam)`, nunca `CShort(... And &HFFFF)`.

### `GridCopiarPegar.vb` — copiar/pegar en cualquier DataGridView
`Ctrl+C` copia el rango en TSV (lo que Excel entiende), `Ctrl+V` pega desde el
portapapeles saltando columnas de solo lectura, `Ctrl+D` rellena hacia abajo, y
un menú contextual con lo mismo. Soporta decimales y rangos.

No confundir con `ActivarCopiarPegar` de `Form_09_Vigas`: ese copia **una** celda
y hace `Integer.TryParse` al pegar, así que descarta decimales. Sirve allá porque
sus grillas son conteos de barras; para cualquier otra cosa usar `GridCopiarPegar`.

---

## Compilar y verificar

```powershell
$msb = "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe"
& $msb PROGRAMA_ARCO.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 /nologo /v:minimal
```

**Trampa del `.sln`:** la combinación `Release|Any CPU` **no compila ningún
proyecto** y aun así devuelve `ExitCode = 0`. Hay que pasar `/p:Platform=x64`.
Verificar siempre el `LastWriteTime` del `.exe` o buscar la línea
`Programa_ARCO -> ...` en el log; no confiar solo en el código de salida.

| Solución | Proyecto | Salida |
|---|---|---|
| `Release\|x64` (la que se usa) | `Debug\|x64` | `bin\x64\Debug\ARCO.exe` |
| `Debug\|Any CPU` | `Release\|Any CPU` | `bin\Release\ARCO.exe` |
| `Release\|Any CPU` | *(no compila)* | — |

**Compilar NO basta en WinForms.** Dos bugs de esta clase llegaron a producción el
2026-09-15, ambos `NullReferenceException` en el constructor e invisibles para el
compilador: un control del Designer sin su `New`, y un `Handles X.TextChanged` que
corre **dentro de `InitializeComponent`** y tocaba una lista aún en `Nothing`.

Verificar **instanciando** los formularios tocados:
```powershell
$asm=[Reflection.Assembly]::LoadFrom($exe)
$f=[Activator]::CreateInstance($asm.GetType("ARCO.Form_XX"))
```
El `InnerException.StackTrace` da archivo y línea exactos.

Ojo con `<OptionalField>` + `<OnDeserialized>`: **OnDeserialized solo corre al
deserializar**, no al hacer `New`. Un campo lista necesita **además** su
inicializador en línea (`As New List(Of ...)`), porque BinaryFormatter tampoco
ejecuta inicializadores. Hacen falta los dos.
