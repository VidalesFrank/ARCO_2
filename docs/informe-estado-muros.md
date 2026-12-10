# Informe de Estado del Proyecto — edificios de muros

Documento interno de ARCO. **Formato = plantilla de la empresa; contenido = ARCO.**

- El formato (encabezado con logo, tablas gris oscuro / gris claro, casillas ✓, celdas de
  gráficos, espacios, viñetas ➢) sale de `Resources/PlantillaInformeEstadoMuros.docx`, que es
  `FormatosRevisión/Prueba_Reporte.docx` **sin el texto de ejemplo**: donde había texto escrito
  a mano para un proyecto hay un marcador.
- ARCO llena los marcadores con su redacción, sus gráficos y las casillas. Los criterios y las
  reglas de redacción están aquí y en el código.

(Del 2026-12-03 por la mañana a la tarde el informe se armó sin plantilla, sobre el membrete del
Reporte de Revisión; el ingeniero pidió conservar el estilo de la plantilla.)

## Qué es y cuándo se usa

Revisión **conceptual** de un edificio de muros de concreto reforzado, en etapa temprana,
**antes** de tener el refuerzo diseñado. **No necesita refuerzo**: al importar, `tw_Planos` /
`Lw_Planos` toman los del modelo. Sí necesita: Calcular (macroparámetros), las combinaciones de
ALR y sísmicas (protagónicos) y el área en planta (densidad).

Se abre desde Resultados de muros → Reportes → "Informe de estado del proyecto…" y desde la página de Muros (`Form_InformeEstadoMuros`).

## Dónde vive cada cosa

| Pieza | Archivo | Qué hace |
|---|---|---|
| Plantilla | `Resources/PlantillaInformeEstadoMuros.docx` (recurso `PlantillaInformeEstadoMuros`) | Formato de la empresa con marcadores |
| Generar la plantilla | `docs/plantillas/hacer_plantilla_informe_estado.py` | `Prueba_Reporte.docx` → plantilla (texto de ejemplo → marcadores) |
| Datos | `Funciones/InformeEstadoMurosRedaccion.vb` → `InformeEstadoMurosDatos.Recopilar` | Reúne todo desde las fuentes ya unificadas del módulo |
| Redacción | mismo archivo → `InformeEstadoMurosRedaccion` | Un texto y un veredicto por sección |
| Gráficos | `Funciones/InformeEstadoMurosGraficos.vb` | PNG a partir de los datos (no lee el proyecto global) |
| Perfil de derivas | `Funciones/InformeEstadoMurosDerivas.vb` | Perfil editable; se guarda en `cMuros.PerfilDerivasInforme` |
| Documento | `Funciones/InformeEstadoMurosService.vb` | Llena la plantilla (textos, imágenes, casillas, viñetas) |
| Diálogo | `Formularios/06_Muros/Form_InformeEstadoMuros.vb` | Portada, checklists, **Derivas**, textos editables |
| Pruebas | `ARCO.Tests/InformeEstadoMurosTests.vb` | Datos, redacción, plantilla, perfil y el `.docx` completo |

## Marcadores de la plantilla

Se puede editar la plantilla en Word (colores, espacios, títulos, pies de figura) **sin tocar el
código**, siempre que los marcadores queden. Un marcador puede quedar partido en varias corridas
(Word lo hace al editar): el motor lo junta y respeta el formato de las corridas vecinas
(p. ej. el "m²" en superíndice). La prueba `Plantilla_TieneTodosLosMarcadoresQueLlenaArco`
falla si falta un marcador o si aparece uno que ARCO no llena.

| Marcador | Contenido |
|---|---|
| `{Fecha_Informe}` `{Nombre_Proyecto}` `{Direccion_Proyecto}` `{Propietario}` `{Sistema_Estructural}` `{N_Pisos}` `{Area_Planta}` `{Responsable}` `{Revisado_Por}` | Portada (Revisado por: una persona por línea → salto de línea) |
| `{Figura_Proyecto}` | `Info.Imagen` (vacío si no hay) |
| `{Recibida_ItemN}` `{Recibida_ChkN}` `{Recibida_ObsN}` (N = 1..4), ídem `Avance_` | Checklists. `Chk` = "P" en Wingdings 2 (✓) si el estado es Recibido/Completo; vacío si no. Parcial / En proceso sin observación → la observación dice el estado |
| `{Densidad_X}` `{Densidad_Y}` | Densidad en % ("sin área" si falta el área) |
| `{Obs_Densidad}` `{Obs_Derivas}` `{Obs_ALR}` | Observaciones del análisis conceptual |
| `{Texto_Protagonicos}` `{Obs_Espesores}` `{Obs_ResumenALR}` `{Obs_FactorForma}` | Anexos y Tabla 1 |
| `{Intro_Recomendaciones}`, `{Recomendaciones}` | El párrafo con `{Recomendaciones}` se **repite** por viñeta |
| `{Grafico_Derivas}` `{Grafico_ALR_Muros}` `{Grafico_MurosProtagonicosPlanta}` `{Grafico_SeleccionMurosProtagonicos}` `{Grafico_EspesorMurosPlanta}` `{Grafico_EspesorMurosAltura}` `{Grafico_PorcentajeMurosEspesor}` `{Grafico_ALR_Grupos}` `{Grafico_FactorForma}` `{Grafico_ALR_Todos}` | Un párrafo que **solo** tiene el marcador se reemplaza por la imagen. Las figuras de ARCO (200 ppp) van a su **tamaño físico**; solo se reducen si no caben en la celda (o 18 cm fuera de tablas). Alto máx. 11 cm en celda, 23.5 cm fuera |

## Regla de redacción

1. **El texto dice solo lo que los datos sostienen.** Si falta un dato, lo dice
   ("no se definió el área en planta", "no hay derivas para la dirección Y") y el veredicto
   queda en "Sin dato". Nunca rellena con un texto genérico.
2. **Números en formato colombiano** (coma decimal): `0,80 %`, `0,20 m`.
3. **Sin conclusiones que el ingeniero no haya fijado** (ver "Criterios por confirmar").
4. El ingeniero ve cada texto en el diálogo y lo puede editar; lo que quede en el cuadro es
   lo que va al informe. "Restablecer textos de ARCO" vuelve a la redacción automática.

## Estructura del informe

### 1. Información general del proyecto
Tabla PARÁMETRO / DESCRIPCIÓN: fecha, nombre, dirección, propietario, sistema estructural,
descripción (pisos · área en planta · altura de muros · número de muros X/Y), elaborado por,
revisado por. Los pisos salen de los muros (`MurosMacroService.NumeroPisos`), **no** de
`Info.NPisos`, que nunca se asigna.

### 2. Información recibida y 3. Detalles de avance
Tablas DETALLE / VERIFICACIÓN / OBSERVACIONES con los estados del diálogo
(Recibido · Parcial · Pendiente / Completo · En proceso · Pendiente).

### 4. Análisis conceptual
Tabla **DETALLE · RESULTADO · VERIFICACIÓN · OBSERVACIONES** y, debajo, las figuras.
(La plantilla metía el gráfico dentro de la celda de verificación; quedaba ilegible y sin
veredicto.)

| Fila | Resultado | Verificación | Fuente |
|---|---|---|---|
| Densidad de muros | X = …% · Y = …% | Informativo | `cMuros.Densidad_X/Y`, `IM_X/Y`, `Info.Area` |
| Derivas en altura | Máx. X · Y | ✓ si X **y** Y ≤ 1 % (y fisuradas × 0,7 ≤ 1 %) | ver "Derivas" |
| ALR | Máx. protagónicos | ✓ si ningún protagónico supera el límite (35 %, editable) | `Muro.ALR_G/ALR_D` |

**Densidad.** ΣAg / área en planta típica; IM = densidad / pisos. Única definición:
`MurosMacroService.ActualizarDensidades` (Ag = tw·Lw de la sección de **base**). Se recalcula al
guardar Información General, al escribir el área en el diálogo y al generar el informe. Hasta
2026-12-03 quedaba guardada con el área que hubiera al pulsar Calcular (área escrita después →
densidad 0) y usaba la última sección de la lista, no la de base. El área se lee con punto o coma
(`MurosMacroService.LeerNumero`). Si una dirección tiene
menos de 2/3 de la densidad de la otra, el texto lo señala como la dirección que gobierna.
No hay umbral de la empresa → la fila es **informativa** (no se inventa un ✓).

**Derivas.** Se ven y se corrigen en la pestaña **Derivas** del diálogo (tabla por piso + vista
previa). Si el ingeniero cambia algo, el perfil se guarda en el proyecto
(`cMuros.PerfilDerivasInforme`, `<OptionalField>`) y el texto dice "revisado por el ingeniero";
"Restablecer" lo borra. El **selector de perfil** ofrece los modos del JSON del plugin NSR-10 (Tangente,
Entrepiso, Centro de masa, Verticales; elástico y fisurado, con sus máximos a la vista) y la tabla de ETABS; la
elección se guarda en `cMuros.Opt_Deriva_Perfil` y el reporte cita la fuente. Sin elegir, se usa el modo preferido del
plugin. El JSON se puede importar desde la misma pestaña. La tabla de ETABS sale, en este orden, de:
1. la tabla de desplazamientos de piso guardada en el proyecto (la misma del dashboard;
   `MurosAlturaService.Derivas`, envolvente de todos los casos);
2. respaldo: Story Drifts del menú Derivas (`ResultadosGlobales.DerivasX/Y`).

Derivas del modelo fisurado (E·Icr): las del mismo perfil del plugin o, con la tabla de ETABS,
`ResultadosGlobales.DerivaCrX/Y` (menú Derivas → modelo fisurado), multiplicadas por **0,7** (NSR-10 A.6.4.1.2). Límite **1 %** (A.6.4.1) por defecto,
**editable por proyecto** en la pestaña Derivas (`MurosAlturaService.LimitesDeriva.De(cm)`), con un campo de
sustento: si se cambia, el texto dice "adoptado para el proyecto", recuerda el de la norma e incluye el
sustento. El agrietado sigue al elástico / 0,7 salvo que se fije uno propio (entonces se compara sin el 0,7). Si cumplen sin fisurar pero no fisuradas, el texto
recomienda rigidizar. Valores de ETABS **sin amplificar**. Si falta una dirección, el veredicto
es "Sin dato" (antes la curva Y del gráfico era una copia de la X).

**ALR** = N / (f'c·Ag), con N = cargas gravitacionales + incremento sísmico. Niveles:
moderado 20 %, aviso 25 % y límite 35 %, **editables por proyecto** en Parámetros de diseño →
"Condiciones del proyecto" (`MurosFichaService.LimitesALR.De(cm)`; los usan también el dashboard y el
Resumen Ejecutivo). El aviso se redacta para los protagónicos que lo alcanzan y **no cambia el veredicto**.
Solo los **protagónicos** deciden el veredicto; los no protagónicos que superan el límite se
listan con su valor y la frase de la plantilla ("no desempeñan un papel significativo frente a
los desplazamientos… se verificará su detallado de confinamiento").

### 5. Anexos
1. Ubicación y nomenclatura en planta (`MuroService.FiguraMurosPlanta`).
2. Determinación de los muros protagónicos (criterio del ingeniero, 2026-12-10;
   `MurosMacroService.ActualizarProtagonicos`, única ruta). Por dirección, de mayor a menor %Vb:
   se agregan muros hasta acumular al menos el **mínimo** (40 %); desde ahí se sigue hasta el primer
   **salto** (un muro que toma ≤ 75 % del anterior) y, en todo caso, hasta llegar al **tope** (80 %).
   Los tres valores son del proyecto, no una regla estricta. El ingeniero incluye o retira muros con
   un clic en `Form_Muros_Protagonicos` (planta + %Vb acumulado); el ajuste a mano manda sobre la
   regla, sobrevive a Calcular y al `.esm`, y el texto y la figura lo dicen ("(+)" / "(–)").
3. Espesor de muros: planta de espesores en la base y **pisos con cada espesor** por muro
   protagónico (espesores redondeados a 1 cm: 0,15 y 0,1500001 son el mismo).
4. **Resumen del análisis de muros** — tabla PARÁMETRO · RESULTADO · VERIFICACIÓN · OBSERVACIÓN:
   - *Espesor de muros*: por grupo (dirección × protagónico/demás), cuántos muros
     comparten cada variación en altura (hasta 3), medida en cada muro respecto a su propia base.
   - *ALR máxima por grupo*: estático y dinámico, protagónicos y demás.
   - *Factor de forma* BL/BT de la huella de los muros (`InformeEstadoMurosDatos.CargarHuella`),
     con figura propia (huella + envolvente + cotas). Se describe (alargada si > 2,0) y desde **3,5**
     se resalta una ADVERTENCIA en rojo (`FACTOR_FORMA_ADVERTENCIA`, `ResaltarAdvertencias`).
   - *Torsión* (`MurosTorsionService`): **no se deduce de la forma**. Deriva máxima / deriva promedio por
     piso, de la tabla Story Max Over Avg Displacements, solo con los casos de sismo de cada dirección;
     1,2 = irregular (1aP), 1,4 = extrema (1bP), NSR-10 Tabla A.3-6. Lectura preliminar: vale si los casos
     incluyen la torsión accidental. Se omiten los pisos con Δprom < 10 % del máximo del caso. Sin la
     tabla (o sin la columna Average) el texto dice que no se evaluó.
     `MuroService.CalcularGeometriaMuros` arrancaba la envolvente en (0, 0): incluía el origen de
     ETABS y BL/BT salía mal si el edificio no estaba sobre él (corregido 2026-12-03).
   Figuras: % de muros por espesor de base y ALR máximo por grupo (las dos que la plantilla
   pedía y ARCO no generaba).

### 6. Análisis preliminar y recomendaciones
Viñetas que ARCO propone (dirección que gobierna y desde qué piso, muros por reforzar, rigidez H/Tcr, ALR por
encima del aviso, forma y torsión; sin repetir las observaciones) y que el ingeniero edita, borra o
completa (una por línea en el diálogo).

## Criterios por confirmar con el ingeniero

| Tema | Situación | Mientras tanto |
|---|---|---|
| Umbral de densidad de muros | Resuelto 2026-12-10: sin umbral | Fila informativa |
| ALR para el veredicto | Resuelto 2026-12-10: 35 % límite, 25 % aviso, 20 % moderado | Editables por proyecto |
| Factor de forma y torsión | Resuelto 2026-12-10: forma descriptiva, advertencia ≥ 3,5; torsión por Δmáx/Δprom | — |
| Criterio de protagónicos | Resuelto 2026-12-10: 40 % / salto 75 % / tope 80 % + ajuste a mano | Editable por proyecto |
| Imagen del proyecto en la portada | Resuelto: `Info.Imagen` (Información General) | — |

Cuando el ingeniero decida, cambiar la constante en `InformeEstadoMurosRedaccion`, ajustar el
texto y esta tabla, y la prueba correspondiente.

## Diferencias con la plantilla original

- Mismo formato; el texto de ejemplo (de otro proyecto) se reemplazó por la redacción de ARCO.
- "Revisado por" ya no está fijo en la plantilla (el diálogo lo propone, editable).
- Se generan las figuras que la plantilla pedía y ARCO no tenía: ALR por grupo, % de muros por
  espesor y factor de forma.
- Gráfico de derivas: X e Y reales, fisuradas × 0,7, eje automático y línea del 1 %
  (antes eje fijo 0–1,1 %, Spline y la Y copiada de la X).
- Gráfico de ALR: muros rotulados, gravitacional y dinámico lado a lado, protagónicos marcados
  y barras rojas sobre el límite (antes sin nombres y con la diferencia D − G apilada).
- Espesor en altura cuenta pisos con tolerancia de 1 cm (antes comparaba `Single` con `=`).


## Figuras (revisión 2026-12-03, a partir del informe de La Colina)

| Problema observado | Qué se hizo |
|---|---|
| Se dibujaban grandes en píxeles y Word las reducía: letra impresa de 5–6 pt | Cada figura se dibuja al tamaño final (celda 10.4 cm, página 17.5 cm) a 200 ppp; letra de 6.5–9 pt reales |
| Cada figura con su estilo; 0,15 m azul en una y naranja en otra | Franklin Gothic, X azul / Y naranja siempre, color fijo por espesor (verdes, más oscuro = más grueso) |
| ALR de 111 muros en 10 cm, ilegible | Celda: ≤ 15 protagónicos con mayor ALR + conteo sobre 20 % y 35 %. Anexo 3 / Figura 5: todos los muros, X e Y lado a lado, gravitacional como barra interior, protagónicos con ★ |
| Plantas en lienzo fijo (media figura en blanco), nombres encimados, cotas dentro | Lienzo con la proporción del edificio; rótulos que prueban seis posiciones y se omiten si chocan (los protagónicos siempre); cotas afuera; se avisa cuántos quedaron sin rótulo |
| Selección de protagónicos sin nombres ni corte | Barras %Vb + acumulado, X e Y, línea de corte con el % acumulado, nombres de protagónicos |
| Espesor en altura = "número de pisos" apilados | Alzado: una columna por protagónico, cada tramo a su cota real y del color de su espesor; eje por piso |
| Derivas con eje en metros | Eje rotulado por piso; máximo de cada dirección marcado y en la leyenda; el texto avisa si la máxima está en el último nivel y supera 1.3 × la del inferior |
| Fila del factor de forma partida entre páginas ("BL" huérfano) | Todas las filas de las tablas con `cantSplit` |
