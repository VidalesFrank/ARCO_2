# Laboratorio de elementos de borde — modo experimental

**Estado:** etapas 1–3 completas y etapa 4 en primera versión: **Muros → "Laboratorio EB (experimental)"**, con el muro de referencia.
**Alcance:** herramienta de estudio. **No** alimenta el diseño de muros, **no** escribe en el
`.esm` y **no** reemplaza la verificación de `Form_06_00_PagInfoMuros`. Se habilita como
diseño solo cuando el ingeniero lo apruebe.

Código: `DiagramaInteracción/Formularios/06_Muros/LaboratorioEB/` (espacio de nombres
`ARCO.LaboratorioEB`). Pruebas: `ARCO.Tests/LaboratorioEBTests.vb` (23 pruebas).

---

## 1. Diagnóstico de la arquitectura actual

| Pieza | Dónde | Qué hace hoy | Uso en el laboratorio |
|---|---|---|---|
| Muro / SeccionMuro | `Clases/Muros` | Muro = secciones agrupadas por etiqueta de pier, una por piso, con Lw/tw, fc/fy, Z sup/inf, refuerzo Top/Bot, combinaciones | Fuente de geometría, refuerzo y fuerzas por nivel |
| Clim NSR-10 | `MuroService.EB_C` | `lw/[600·max(δu/hw, 0.007)]` (DMO 0.0035, criterio de la empresa) | Método A lo replica |
| δu | `cMuros.D_Techo_X / _Y` | **Un número por dirección que el usuario escribe** en Opciones. No se importa de ETABS | Limitación principal (§2) |
| Veredicto EB | `Form_06_00_PagInfoMuros` ~L1029 | Requiere EB si `c > Clim/Opt_Factor_CLim` (0.9 por defecto: tolerancia de la empresa) | El laboratorio muestra C/Clim crudo contra 1.00 y la tolerancia de la empresa aparte |
| c nominal | `AnalisisSeccionV2Service.CalcularEjeNeutroDadoP` | Whitney, εcu = 0.003, bisección en c dado Pn; descuenta 0.85·f'c en barras comprimidas | **Cnom**, sin cambios |
| Fibras / M-φ | `Funciones_10_AnalisisSeccion.MomentoCurvatura10` + `EvalFibras` (privado) | Barrido de curvatura con Mander/Popovics | **Cdemanda** vía un envoltorio público nuevo, `EjeNeutroBajoCurvatura10` (no cambia `EvalFibras`) |
| Combinaciones C | `cMuros.Lista_Combinaciones_C_X/_Y` | Combinaciones de sismo principal por dirección | Selector de combinación |
| Dirección del muro | `DireccionPorAngulo(AxisAngle)` | X / Y | Proyectar desplazamientos al plano del muro |
| Altura real | `MurosMacroService.ActualizarAlturaYEsbeltez` | Hw = máx Z sup − mín Z inf | H del método A |
| Joints | `cJoint` (zapatas/pilas) | Coordenadas por `ObjectLabel` | Base para leer desplazamientos por nodo |
| Visual | `MuroService.Charts`, `Form_SeccionMuroViewer` (GDI+), `GraficosResumen` | Diagramas P-M, sección, dashboards | Reutilizar sección GDI+ y la paleta |

Riesgos identificados:
- La agrupación por etiqueta de pier **supone** continuidad. El laboratorio debe comprobar
  huecos de cota, cambios de lw/tw/f'c y cambios de dirección antes de evaluar (etapa 5).
- `EvalFibras` usa el `fy` general, no `RefuerzoSimple.Fy`. La malla (490 MPa) entra con
  420 MPa en Cdemanda. Hay que corregirlo **en el laboratorio** antes de usar muros con malla.

## 2. Información disponible y faltante

**Disponible:** Pier Forces (P, V2, V3, T, M2, M3 Top/Bot por combinación), secciones por piso,
cotas, refuerzo (incluida malla), materiales, combinaciones de diseño y de sismo por dirección,
coordenadas de nodos.

**Faltante (hay que importarlo; nombres por verificar contra E17/E23 y la API):**

| Tabla | Para qué | Nota |
|---|---|---|
| Joint Displacements (U1, U2, U3, R1, R2, R3) | Métodos B, C, D (U) y E (U3 de los extremos) | Requiere saber qué nodos pertenecen a cada pier |
| Area Connectivity + Pier Assignments | Mapa pier → nodos por nivel | Sin esto, solo desplazamiento de diafragma |
| Diaphragm Center of Mass Displacements (UX, UY, RZ) | Alternativa: u del pier = u_CM + RZ × brazo (diafragma rígido) | Más simple; no da U3 |
| Story Definitions | Nombres y cotas de piso | Se puede derivar de Z |
| Modal: desplazamientos por modo + periodos | Curvatura modal y combinación CQC **de la curvatura** | Ver §3.8 |
| Pier boundary element design (ETABS) | Benchmark (§8) | C Depth, C Limit, estación, borde |

## 3. Fundamentación revisada

Convenciones: m, kN, rad, 1/m; compresión positiva. Cada **nivel** es la sección en esa cota
(base del entrepiso de arriba). Las magnitudes de **entrepiso** (deriva, φ promedio por
rotaciones) se reportan en la sección de la base de su entrepiso, que es la crítica del tramo.

### 3.1 A — NSR-10 C.21.9.6.2 (normativo)
`Clim = lw / [600·max(δu/hw, 0.007)]`, `índice = Cnom/Clim`, **solo** en la sección crítica.
En los demás niveles es una extensión comparativa y se rotula así.
Cnom = c para **Pu mayorada y resistencia nominal** (no el c bajo un momento cualquiera).
Aviso (no bloqueo) si hw/lw < 2: ACI 318-14 restringe el método a hw/lw ≥ 2; el texto de NSR-10
debe confirmarse.

**De dónde sale la fórmula (útil para comparar).** Si todo δu es plástico, la curvatura es
constante en lp = lw/2 y la rotación es concentrada, entonces φu ≈ δu/(hw·lp) y
c = εcu/φu = 0.003·hw·lw/(2·δu) = lw/(667·δu/hw). La norma usa 600 (más conservador).
**A es un caso particular de F**: los dos métodos solo difieren en las hipótesis.

### 3.2 B — Altura restante (comparativo)
`ri = |uH − ui|/(H − zi)` y `Clim,i = lw,i/[600·max(ri, 0.007)]`. En la cubierta no se evalúa
(división por cero). Si δrel tiene signo contrario al de uH, se marca. No es reproducción
certificada de RAM ni de ETABS.

### 3.3 C — Deriva de entrepiso (investigación)
`γi = (ui − ui−1)/hi`. Advertencia fija: incluye la rotación acumulada de abajo y la
deformación por cortante; no mide curvatura local.

### 3.4 D — Curvatura por diferencias finitas (investigación)
`φi = 2/(hi + hi+1)·[(ui+1 − ui)/hi+1 − (ui − ui−1)/hi]` (con alturas iguales queda
(ui+1 − 2ui + ui−1)/h²). Bordes:
- **Base**, a elegir: *empotrado* (θ0 = 0 ⇒ φ0 = 2(u1 − u0)/h1²), *extrapolado* (lineal desde
  φ1 y φ2) o *no evaluable*. Una rotación rígida solo da φ0 = 0 con *extrapolado*: el empotrado
  la contradice por definición.
- **Cubierta**: no evaluable.

`Clim,φ = εlim/|φ|`. Si |φ| < 1e-7 1/m, Clim = ∞ ("no gobierna"). No se recorta a lw.

**Observación clave:** `Cdemanda/Clim,φ = φ·Cdemanda/εlim = εc/εlim = IDε` (el método G).
El índice de D **es** un chequeo de deformación, y solo tiene sentido con Cdemanda. Con Cnom
se rotula "indicador aproximado".

### 3.5 E — Curvatura por rotaciones (investigación)
θ por mínimos cuadrados `v(x) = a + b·x` sobre los nodos de la sección (x local desde el
centro); θ = b. R² < 0.95 ⇒ aviso de que la sección no queda plana (con dos nodos el ajuste es
exacto y R² no informa). `φprom = (θi+1 − θi)/h` es la curvatura **promedio** del entrepiso,
no la máxima localizada.

### 3.6 F — Reconstrucción elástica + plástica (investigación)
`φ(z) = φe0(1 − z/H) + φp(z)`, con φp triangular (`φp0·max(1 − z/Lp, 0)`) o uniforme en Lp.
- `δe = φe0·H²/3` ⇒ `φe0 = 3δe/H²`
- triangular: `δp = φp0(H·Lp/2 − Lp²/6)`; uniforme: `δp = φp0(H·Lp − Lp²/2)`

La deformada se integra numéricamente (θ = ∫φ, u = ∫θ, Simpson por segmento, límites
laterales en el quiebre de Lp) y se exige `|u(H) − δ|/δ ≤ 1e-4`. La fracción plástica y Lp son
hipótesis a calibrar, y se muestran como tales.

### 3.7 G — Fibras extremas
`ε(x) = ε0 + φ·x`; εizq, εder, εcompresión ≥ 0, εtracción ≥ 0 como magnitud, c desde la fibra
más comprimida (∞ con compresión uniforme, 0 con tracción completa, > lw si el eje neutro queda
fuera). `IDε = εcompresión/εlim`. Una tracción alta **no** cuenta como demanda de compresión.

### 3.8 Lo que no se puede hacer con envolventes
Restar o derivar máximos de una envolvente (CQC, SRSS, máx/mín de historia) mezcla instantes
distintos. Lo consistente es calcular la curvatura **por modo** y luego combinarla (CQC), o
**en cada paso** de la historia y luego envolver. En el laboratorio: los desplazamientos de una
envolvente se aceptan solo con la etiqueta "no simultáneos", y en ese caso D/E quedan como
indicadores. También hay que declarar si δ es elástico, de diseño (amplificado) o no lineal,
para no amplificar dos veces.

### 3.9 Análisis seccional
- **Cnom**: Whitney, εcu = 0.003, motor existente.
- **Cdemanda**: fibras bajo la φ demandada y la misma P. Hay dos modelos de concreto, sin
  confinamiento en ninguno:
  - *No confinado parabólico*: se descarga a 0 en ε = 0.003.
  - *Popovics sin confinar*: f'cc = f'c, sin descascaramiento.
- **Hallazgo:** con concreto que se descarga, **P(c) no es monótona**. La bisección pura daba
  equilibrios falsos (c = 3.24 m con M ≈ 0). Ahora se barre c hasta el **primer** cruce y luego
  se biseca. Si con el modelo no confinado la fibra extrema supera 0.003, el estado se declara
  **no admisible**, no se inventa un c.
- No se introducen momentos reducidos por R en el análisis de fibras: la demanda entra como
  **curvatura** compatible con δ.

## 4. Ejemplo manual completo

Muro de 10 pisos × 3.00 m (H = 30 m), lw = 4.00 m, tw = 0.25 m, f'c = 28 MPa, fy = 420 MPa,
δ = 0.285 m, εlim = 0.003.

### 4.1 Caso A
δu/hw = 0.285/30 = 0.0095 > 0.007 → Clim = 4/(600 × 0.0095) = **0.701754 m**.
Con Cnom = 1.35 m: 1.35/0.701754 = **1.92375**. ✔ (prueba `CasoA_NSR10_ClimEIndice`)

### 4.2 Caso B (diferencias finitas, h = 3 m)
- φ1 = (0.0294 − 2·0.0074 + 0)/9 = **1.622222e-3** 1/m → Clim,φ = 0.003/φ1 = **1.849315 m**
- φ2 = (0.0584 − 2·0.0294 + 0.0074)/9 = **7.77778e-4** → **3.857143 m**
- Base empotrada: φ0 = 2·0.0074/9 = 1.644e-3. ✔

### 4.3 Caso C (reconstrucción, Lp = 2.00 m, fracción plástica 0.65)
- δp = 0.18525, δe = 0.09975
- φe0 = 3·0.09975/900 = **3.325e-4**
- H·Lp/2 − Lp²/6 = 30 − 0.6667 = 29.3333 → φp0 = 0.18525/29.3333 = **6.31534e-3**
- φ0 = **6.64784e-3** → Clim,φ,0 = **0.45127 m**
- u(H) integrado = 0.285 (error < 1e-4). ✔

### 4.4 Caso seccional (equilibrio explícito)
Refuerzo: en cada borde, 3 pares de #6 (284 mm²) a 0.05, 0.15 y 0.25 m del borde, en dos
cortinas. Alma: #4 (129 mm²) a 0.25 m, en dos cortinas, de y = −1.50 a +1.50 (13 × 2). En total
38 barras y As = 6 762 mm². Pu = 3 000 kN. β1 = 0.85.

Ecuaciones, para un c dado:
- a = β1·c
- Cc = 0.85·f'c·tw·a
- εsi = 0.003·(c − di)/c
- fsi = clamp(Es·εsi, ±fy) − 0.85·f'c si di < c
- Pn = Cc + ΣFsi; se itera c hasta Pn = Pu

Resultado (cálculo independiente en Python, `manual_seccion.py`):

| y [m] | n | As [mm²] | d [m] | εs | fs [MPa] | F [kN] |
|---|---|---|---|---|---|---|
| 1.950 | 2 | 568 | 0.050 | +0.002814 | +420.0 | +225.0 |
| 1.850 | 2 | 568 | 0.150 | +0.002443 | +420.0 | +225.0 |
| 1.750 | 2 | 568 | 0.250 | +0.002071 | +414.2 | +221.8 |
| 1.500 | 2 | 258 | 0.500 | +0.001142 | +228.4 | +52.8 |
| 1.250 | 2 | 258 | 0.750 | +0.000213 | +42.6 | +4.9 |
| 1.000 | 2 | 258 | 1.000 | −0.000716 | −143.2 | −36.9 |
| 0.750 | 2 | 258 | 1.250 | −0.001645 | −329.0 | −84.9 |
| 0.50 … −1.50 | 2 c/u | 258 c/u | 1.50 … 3.50 | ≤ −0.00257 | −420 | −108.4 c/u |
| −1.750 / −1.850 / −1.950 | 2 c/u | 568 c/u | 3.75 / 3.85 / 3.95 | ≤ −0.0109 | −420 | −238.6 c/u |

**c = 0.80736 m**, a = 0.68626 m, Cc = 4 083.2 kN, ΣP = 3 000.0 kN, **Mn = 9 804.9 kN·m**.
`CalcularEjeNeutroDadoP` de ARCO da lo mismo (prueba `Seccion_Cnom_CoincideConElCalculoAMano`).

Encadenado con los casos anteriores:

| | Clim | C | Índice | Lectura |
|---|---|---|---|---|
| A (normativo, base) | 0.7018 | Cnom 0.8074 | **1.15** | Requiere EB (con la tolerancia de la empresa, 0.8074 > 0.7018/0.9 = 0.7797, también) |
| LEB,h = max(c − 0.1lw, c/2) | | | 0.4074 m | |
| D, nivel 1 (φ = 1.62e-3) | 1.8493 | Cdem 0.989 | 0.53 | εc = 0.0016 |
| F, base (φ = 6.65e-3) | 0.4513 | Cdem 0.771 (Popovics) | **1.71** | εc = 0.0051 > 0.003; con el modelo no confinado, **no admisible** |

Dos lecturas de ingeniería:
1. D (con desplazamientos elásticos) ve en la base una curvatura ~4 veces menor que F: la
   concentración plástica no aparece en un modelo lineal.
2. F con Cdemanda da un índice mayor que el normativo. Con estas hipótesis (fracción plástica
   0.65, Lp = lw/2), la fórmula de la NSR-10 no es la más exigente. Esto es una hipótesis a
   calibrar, no una conclusión.

## 5. Arquitectura del motor (implementada)

```
LaboratorioEB/
  LabEB_Modelos.vb     NivelLab, MuroLab (+Validar), ParametrosLabEB, ResultadoNivelLab,
                       ResultadoMetodoLab, IMetodoEB, ReglasLab (Clim, índice, semáforo)
  LabEB_Cinematica.vb  Derivas, Curvaturas (no uniformes + base), RotacionPorRegresion (R²),
                       ReconstruirVoladizo, Interpolar
  LabEB_Metodos.vb     MetodoA … MetodoF (IMetodoEB), EstadoFibras (G), CatalogoMetodosEB
  LabEB_Seccion.vb     SeccionMuroLab: Cnom (Whitney existente), Cdemanda (fibras), fábrica
  LabEB_Detallado.vb   LEB,h = max(c − 0.1lw, c/2); LEB,v = max(lw, Mu/4Vu)
```

Cada resultado lleva: Id, clase (Normativo / Comparativo / Investigación), referencia,
hipótesis, advertencias, parámetros y, por nivel: magnitud, Clim (∞ / NaN), C y **TipoC**
(Nominal / Demanda), índice, estado, ecuación con sustitución e intermedios.
Sin C no hay índice (gris): nunca se inventa.

Pendiente en el motor (etapa 5):
- ✔ `MuroLabFactory` (`LabEB_Proyecto.vb`) desde el `Muro`: nivel = sección por `Coor_Z_Bot` (z desde la base),
  sección del DI de cada piso (`RefuerzoParaDI`, malla incluida), **Pu = Pu gobernante del c de ARCO**
  (`CalcularC_SeccionPorDireccion`: el Cnom del laboratorio coincide con el c de ARCO), δu = `D_Techo_X/Y`,
  pisos sin desplazamiento (NaN: D y E no evaluables, F solo con δu), Mu/Vu de la base para la extensión.
  ✔ Desplazamientos por piso (`LabEB_Desplazamientos.vb`, `DesplazamientosLab`): Story Drifts (se integra con
  las alturas del muro), Diaphragm Center Of Mass Displacements (UX/UY) o Story Max Over Avg (Maximum), E17/E23
  por encabezado; traslado por **nombre de piso**, perfil **relativo a la base del muro**, sin inventar pisos
  faltantes. Se pide la hoja de **desplazamientos** (las derivas se calculan de ella); se guarda en el proyecto
  (`TablasEtabs.TablaDesplazPiso`): la toma la importación de Pier Forces si viene en el mismo Excel y, si falta,
  el laboratorio la solicita al abrir. Story Drifts del proyecto queda como respaldo, solo en la sesión. Modos: solo δ en cubierta / forma de ETABS escalada a δ / valores de ETABS. Caso por defecto = el de
  mayor u en la cubierta. Story Drifts = máximo del piso (envolvente superior), diafragma = sin torsión.
  Falta: chequeo de continuidad (cambios de lw/tw/f'c).
- Respeto de `RefuerzoSimple.Fy` en Cdemanda.
- Evaluación por borde y por sentido (izquierdo / derecho × sismo + / −).
- Combinación modal de curvaturas.

## 6. Propuesta visual (etapa 4 — implementada en v2, ver al final de la sección)

```
┌─ LABORATORIO EB · EXPERIMENTAL ─────────────────────────────────────────────────────────┐
│ Muro [MW-3 ▾]  Comb [27_d OrtX ▾]  Sentido [+X ▾]  Borde [Izq|Der]  Método [A B C D E F]│
│ [Actualizar] [Comparar] [Reporte]   H 30.0 m · lw 4.00 · δmáx 0.285 · φmáx 6.6e-3 ·     │
│                                      C/Clim máx 1.71 · εc máx 0.0051 · 3 niveles con EB  │
├──────────┬──────────────────────────────────────────────────────────────┬───────────────┤
│ MUROS    │ Alzado │ Deformada │  u  │  φ  │ C vs Clim │ C/Clim │ EB      │ PARÁMETROS    │
│ ▸ MW-1 ✔ │ ▓▓▓▓   │     ╱     │  ╱  │ ▏   │  ·  ┊     │ ■      │ ░  ░    │ δ objetivo    │
│ ▸ MW-3 ⚠ │ ▓▓▓▓   │    ╱      │ ╱   │ ▎   │  · ┊      │ ■■     │ ░  ░    │ εlim 0.003    │
│ ▸ MW-7 ✔ │ ▓▓▓▓   │   ╱       │╱    │ ▍   │  ·┊       │ ■■■    │ ▒  ▒    │ Lp/lw 0.50    │
│          │ ▓▓▓▓ ◀═══ nivel seleccionado, resaltado en todas las columnas ═══▶ │ frac. pl 0.65 │
│          │ ▓▓▓▓   │ ╱         │     │ █   │ ┊●        │ ■■■■■  │ █  █    │ Base: empotr. │
│          │  base  │           │     │     │  1.00 ┆   │   1.00 ┆│ L   R   │ umbral 0.90   │
├──────────┴──────────────────────────────────────────────────────────────┴───────────────┤
│ Sección del nivel: refuerzo · eje neutro · ε(x) · σ(x) · ecuaciones · DI / M-φ           │
├─────────────────────────────────────────────────────────────────────────────────────────┤
│ Tabla: Nivel · z · Pu · Mu · Vu · u · γ · θ · φe · φp · φ · Cnom · Cdem · Clim(A,B,D,F) ·│
│        índices · εc · LEB,h · LEB,v · estado          (ordenar, filtrar, Ctrl+C, Excel)  │
└─────────────────────────────────────────────────────────────────────────────────────────┘
```
- Todas las columnas comparten el eje Z y las líneas de piso; cada una tiene su propia escala.
- Colores: verde < umbral, ámbar ≥ umbral, rojo ≥ 1.00, gris = no evaluable.
- Lo normativo va con trazo lleno; lo comparativo y lo de investigación, con trazo punteado y
  etiqueta.
- El alzado de EB distingue: obligatorio por norma (sólido), sugerido por evaluación mecánica
  (rayado), sin requerimiento y pendiente (gris). El método activo **nunca** borra el
  requerimiento normativo.
- Entrada: Muros → "Laboratorio EB (experimental)", con franja de aviso. Solo lectura.

**v2 (2026-11-28, implementada):** encabezado con método, *Comparar métodos* y tema oscuro/claro;
7 tarjetas KPI (A en la sección crítica, índice máximo del método, Cnom base, εc máx, δ techo,
detallado normativo, niveles que exceden); 7 columnas alineadas dibujadas con GDI+ propio
(alzado, u, φ, C vs Clim, C/Clim, εc, EB) con **línea guía y tarjeta del nivel al pasar el cursor**
(en modo comparar, la tarjeta da el C/Clim de los seis métodos); abajo, tabla con barras y
estados, **sección del nivel** (barras, zonas comprimidas Cnom/Cdem, Clim A/método, LEB,h y
diagrama de deformaciones con εlim) que sigue al cursor, y **lectura para decidir**
(`LecturaLabEB`): primero el veredicto normativo, luego qué métodos exceden en la base, F y D con
εc vs εlim, y si algún exceso no normativo queda por encima de la extensión normativa. Cierra
siempre con que B–F no reducen ni sustituyen el requisito normativo. Exporta PNG a 2× resolución.

## 7. Plan

| Etapa | Contenido | Estado |
|---|---|---|
| 1 | Auditoría | ✔ este documento |
| 2 | Fundamentación + casos manuales | ✔ §3–4 |
| 3 | Motor + pruebas (A–G, sección, detallado) | ✔ base (23 pruebas) |
| 4 | Espacio de trabajo con el muro de referencia (`Form_LaboratorioEB`, `EvaluadorLabEB`) | ✔ v2: interfaz propia nítida (DPI por ventana), comparar métodos, sección con ε, lectura para decidir, KPI, tema claro/oscuro. Falta: reporte |
| 5 | Importación de desplazamientos + `MuroLabFactory` desde el proyecto | ✔ fábrica + selector de muro, lectura "ARCO hoy" frente al método A, desplazamientos por piso de ETABS (15 pruebas) |
| 6 | Benchmark ETABS (C Depth, C Limit, r_ETABS = lw/(600·Clim)) | |
| 7 | M-φ completo por nivel / OpenSeesPy | |

## 8. Validación

1. Casos de referencia A/B/C y caso seccional (§4): automatizados, con tolerancias explícitas.
2. Verificaciones cinemáticas (§13 del encargo): desplazamiento nulo, rotación rígida
   (φ = 0 con deriva ≠ 0), φ constante con alturas variables (exacta), φ triangular (exacta con h
   uniforme), cambio de sentido, cambio de sección, datos incompletos, valores ≈ 0, plano / no
   plano (R²), estados de fibras (compresión completa, eje neutro fuera, tracción completa).
3. Cnom cruzado contra un cálculo independiente (Python) y Cdemanda con invariantes
   (εc = φ·c, monotonía en P, coincidencia de modelos con ε < 0.003, rechazo del aplastamiento).
4. Pendientes: modelos ETABS controlados (voladizo con secciones fisuradas conocidas) para
   calibrar B y comparar con el C Limit de ETABS antes de afirmar cualquier equivalencia; casos
   modales y de historia en varios pasos cuando exista la importación.
