Imports System.Runtime.Serialization

''' <summary>
''' Instancia de dado asociada a un apoyo (joint) del modelo estructural.
''' Referencia a su TipoDado por nombre — un TipoDado alimenta N Dado.
''' Guarda las combinaciones de carga del apoyo y los resultados calculados.
''' </summary>
<Serializable>
Public Class Dado

    ''' <summary>Label del joint de ETABS asociado.</summary>
    Public Property JointLabel As String = ""

    ''' <summary>Coordenada global X del apoyo [m].</summary>
    Public Property X_Global As Double

    ''' <summary>Coordenada global Y del apoyo [m].</summary>
    Public Property Y_Global As Double

    ''' <summary>
    ''' Rotación del dado en planta respecto al norte del modelo [grados].
    ''' Cuando el dado no está orientado con los ejes globales, se rota antes
    ''' de aplicar las cargas (los momentos M2/M3 son globales).
    ''' </summary>
    Public Property AnguloPlanta As Double = 0.0

    ''' <summary>
    ''' Orientación real de la columna (o pedestal) que llega al apoyo, en
    ''' planta y respecto al eje X global [grados, antihorario]. Los lados
    ''' TipoDado.LadoColumna_X/Y se miden en los ejes de la columna.
    ''' Con AnguloPlanta = AnguloColumna la columna queda alineada al dado
    ''' (era el único caso que se podía representar antes del 2026-12-14).
    ''' Se llena desde el módulo de Columnas (por coordenadas) o a mano.
    ''' </summary>
    <OptionalField> Public AnguloColumna As Double

    ''' <summary>Ángulo de la columna medido en los ejes locales del dado [°].</summary>
    Public Function AnguloColumnaRelativo() As Double
        Return AnguloColumna - AnguloPlanta
    End Function

    ''' <summary>Nombre del TipoDado asignado (catálogo cPilotes.TiposDado).</summary>
    Public Property NombreTipoDado As String = ""

    ''' <summary>
    ''' Apoyo directo sobre UNA pila, sin dado: nombre del TipoPilote (Tipo = Pila).
    ''' Excluyente con NombreTipoDado. Los chequeos del dado no aplican y la pila
    ''' toma la axial, el cortante y todo el momento del apoyo.
    ''' </summary>
    <OptionalField> Public NombreTipoPila As String = ""

    Public Function EsApoyoDirecto() As Boolean
        Return Not String.IsNullOrEmpty(NombreTipoPila)
    End Function

    ''' <summary>Tiene asignado un dado o una pila directa.</summary>
    Public Function TieneCimentacion() As Boolean
        Return EsApoyoDirecto() OrElse Not String.IsNullOrEmpty(NombreTipoDado)
    End Function

    ''' <summary>"D1", "Pila P120" o "" para tablas y reportes.</summary>
    Public Function EtiquetaCimentacion() As String
        If EsApoyoDirecto() Then Return "Pila " & NombreTipoPila
        Return If(NombreTipoDado, "")
    End Function

    ''' <summary>
    ''' Cuando True, blindaje contra la clasificación automática: ningún
    ''' recálculo automático pisará la asignación. Mismo mecanismo que
    ''' cApoyo.TipoApoyoManual en el módulo de zapatas.
    ''' </summary>
    <OptionalField> Public AsignacionManual As Boolean = False

    ''' <summary>
    ''' Origen del apoyo en ETABS: "Frame" (Joint Reactions en nodo base) o
    ''' "Pier" (Pier Forces Location=Bottom). Mismo campo que existe en
    ''' cCombinacionPila para trazabilidad.
    ''' </summary>
    <OptionalField> Public SourceType As String = ""

    ''' <summary>Label del elemento ETABS (Column, Frame o Pier).</summary>
    <OptionalField> Public SourceName As String = ""

    ''' <summary>Z global del nodo base [m]. Útil para visualizaciones 3D.</summary>
    <OptionalField> Public Z_Base As Double

    ''' <summary>
    ''' Combinaciones de carga del apoyo (importadas de Joint Reactions o
    ''' ingresadas manualmente). FZ > 0 = compresión sobre el apoyo.
    ''' </summary>
    Public Property Combinaciones As New List(Of CombinacionDado)

    ' ── Resultados del último cálculo (fields para soportar OptionalField) ─
    <OptionalField> Public Pu_Pilote_Max As Double
    <OptionalField> Public Pu_Pilote_Min As Double
    <OptionalField> Public Combo_Gob_Compresion As String = ""
    <OptionalField> Public Combo_Gob_Traccion As String = ""
    <OptionalField> Public CD_Compresion As Double
    <OptionalField> Public CD_Traccion As Double

    ''' <summary>
    ''' C/D del chequeo estructural axial (φPn vs Pu_max) del pilote más cargado.
    ''' 0 si no se pudo evaluar (TipoPilote sin fc/fy/barras).
    ''' </summary>
    <OptionalField> Public CD_Compresion_Estructural As Double

    ''' <summary>
    ''' C/D del chequeo estructural a tracción (φTn vs |Pu_min|) del pilote más
    ''' traccionado. 0 (sentinela) si no hay tracción o no se pudo evaluar.
    ''' </summary>
    <OptionalField> Public CD_Traccion_Estructural As Double

    ' ── STM (NSR-10 C.23): peor C/D de cada categoría del modelo ──────────
    ''' <summary>C/D mínimo entre todos los puntales del modelo STM. 0 = no evaluado.</summary>
    <OptionalField> Public CD_STM_Puntal As Double

    ''' <summary>C/D mínimo entre todos los tensores del modelo STM. 0 = no evaluado.</summary>
    <OptionalField> Public CD_STM_Tensor As Double

    ''' <summary>C/D mínimo entre todos los nodos del modelo STM. 0 = no evaluado.</summary>
    <OptionalField> Public CD_STM_Nodo As Double

    ''' <summary>Nodo superior, los dos criterios (peor columna). Ver cPilotes.NodoSuperiorSinConfinar.</summary>
    <OptionalField> Public CD_NodoSup_SinConfinar As Double
    <OptionalField> Public CD_NodoSup_Confinado As Double

    ''' <summary>Área de acero requerida por STM para tensores en dirección X [cm²].</summary>
    <OptionalField> Public As_STM_X_cm2 As Double

    ''' <summary>Área de acero requerida por STM para tensores en dirección Y [cm²].</summary>
    <OptionalField> Public As_STM_Y_cm2 As Double

    ''' <summary>C/D del tensor en X = As_provisto_X / As_requerido_X. 0 = no aplica.</summary>
    <OptionalField> Public CD_STM_Tensor_X As Double

    ''' <summary>C/D del tensor en Y = As_provisto_Y / As_requerido_Y. 0 = no aplica.</summary>
    <OptionalField> Public CD_STM_Tensor_Y As Double

    ' ── Chequeos adicionales (Pieza 2) ───────────────────────────
    ''' <summary>C/D de punzonamiento del dado (NSR-10 C.11.11). 0 = no evaluado.</summary>
    <OptionalField> Public CD_Punzonamiento As Double

    ''' <summary>C/D de longitud de desarrollo del tensor STM en X (C.23.4.2).</summary>
    <OptionalField> Public CD_LD_Tensor_X As Double

    ''' <summary>C/D de longitud de desarrollo del tensor STM en Y (C.23.4.2).</summary>
    <OptionalField> Public CD_LD_Tensor_Y As Double

    ''' <summary>C/D de cuantía mínima (NSR-10 C.10.5), mínimo entre las caras aplicables.</summary>
    <OptionalField> Public CD_Cuantia_Minima As Double

    ' ── Rigidez del dado y flexo-compresión (Pieza 3) ────────────
    ''' <summary>Relación de rigidez λ = h_dado / L_claro_max entre pilotes.</summary>
    <OptionalField> Public Lambda_Rigidez As Double

    ''' <summary>True si λ ≥ 0.5 (dado rígido → solo axial a los pilotes).</summary>
    <OptionalField> Public EsRigido As Boolean

    ''' <summary>Factor de participación del momento residual al pilote. 0 = rígido.</summary>
    <OptionalField> Public Beta_M As Double

    ''' <summary>C/D mínimo de flexo-compresión entre los pilotes del dado. 0 = no aplica (rígido).</summary>
    <OptionalField> Public CD_FlexoCompresion As Double
    ''' <summary>
    ''' Momento residual en la cabeza de CADA pilote de ESTE dado [kN·m]
    ''' (reparto uniforme de β_M·M del apoyo). Antes del 2026-12-14 se guardaba
    ''' en TipoDado.Pilotes, que comparten todos los dados del tipo: el detalle
    ''' mostraba los momentos del último dado calculado.
    ''' </summary>
    <OptionalField> Public M_Residual_X_Pilote As Double
    <OptionalField> Public M_Residual_Y_Pilote As Double

    ' ── Carga lateral en los pilotes (desde 2026-12-14) ──────────
    ''' <summary>Cortante horizontal máximo por pilote [kN] (VX, VY del apoyo / n).</summary>
    <OptionalField> Public Vu_Pilote_Max As Double
    <OptionalField> Public Combo_Gob_Lateral As String = ""
    ''' <summary>Qlat_Admisible / V por pilote (geotécnico). 0 = no aplica.</summary>
    <OptionalField> Public CD_Lateral As Double
    ''' <summary>φVc / V por pilote (estructural, solo concreto). 0 = no aplica.</summary>
    <OptionalField> Public CD_Cortante_Pilote As Double

    ' ── Servicio y pilas (desde 2026-12-17) ──────────────────────
    ''' <summary>Axial máxima y mínima por pilote con las combinaciones de SERVICIO [kN] (contra Qc / Qt).</summary>
    <OptionalField> Public Ps_Pilote_Max As Double
    <OptionalField> Public Ps_Pilote_Min As Double
    <OptionalField> Public Combo_Gob_Servicio As String = ""
    <OptionalField> Public Combo_Gob_Flexo As String = ""

    ''' <summary>Lo que falta para revisar el apoyo completo ("" = nada). Ver PiloteService.TextoPendiente.</summary>
    <OptionalField> Public MotivoPendiente As String = ""

    ''' <summary>Peores C/D de las pilas del apoyo (PilaService). 0 = no aplica.</summary>
    <OptionalField> Public CD_Pila_Esfuerzos As Double
    <OptionalField> Public CD_Pila_Suelo As Double
    <OptionalField> Public CD_Pila_Cortante As Double
    <OptionalField> Public CD_Pila_Flexo As Double

    ''' <summary>Revisión completa de cada pila del apoyo (una si es apoyo directo).</summary>
    <OptionalField> Public Pilas As New List(Of Elemento_Pila)

    ' ── Dado combinado (varios apoyos sobre un mismo dado) ──────────
    ''' <summary>
    ''' Otros apoyos de ETABS que descansan sobre ESTE dado. El apoyo propio
    ''' (JointLabel, X/Y_Global, Combinaciones…) es el principal: el punto de
    ''' inserción del dado. Vacía = dado de un solo apoyo (lo de siempre).
    ''' La posición de cada apoyo dentro del dado sale de sus coordenadas.
    ''' </summary>
    <OptionalField> Public ApoyosAgrupados As New List(Of ApoyoAgrupado)

    ''' <summary>C/D de flexión del dado combinado como viga entre columnas (0 = no aplica).</summary>
    <OptionalField> Public CD_Flexion_Combinado As Double
    ''' <summary>C/D de cortante en una dirección del dado combinado (0 = no aplica).</summary>
    <OptionalField> Public CD_Cortante_Combinado As Double

    ' ── Flexión y cortante por sección del dado uniapoyo (desde 2026-12-15) ──
    ' Para el dado de un solo apoyo el chequeo como viga no existía: solo quedaba
    ' cubierto por STM. Dual del combinado pero seccionado en X y en Y respecto
    ' a la columna del apoyo. 0 = no evaluado (o es un dado combinado).
    ''' <summary>C/D de flexión del dado como viga en X (cara de columna crítica). 0 = no aplica.</summary>
    <OptionalField> Public CD_Flexion_X As Double
    ''' <summary>C/D de flexión del dado como viga en Y. 0 = no aplica.</summary>
    <OptionalField> Public CD_Flexion_Y As Double
    ''' <summary>C/D de cortante 1 dir en X (a d de la cara de columna). 0 = no aplica.</summary>
    <OptionalField> Public CD_Cortante_X As Double
    ''' <summary>C/D de cortante 1 dir en Y. 0 = no aplica.</summary>
    <OptionalField> Public CD_Cortante_Y As Double
    ''' <summary>C/D mínimo de punzonamiento por pilote individual (C.15.5.4). 0 = no aplica.</summary>
    <OptionalField> Public CD_Punz_Pilote As Double
    ''' <summary>Número (1-based) del pilote que gobierna el punzonamiento. 0 si no aplica.</summary>
    <OptionalField> Public Pilote_Critico_Punz As Integer

    ' ── Posición del dado respecto a sus apoyos ──────────────────
    ''' <summary>
    ''' Dónde queda el dado respecto a los apoyos (ver DadoCombinadoService.PuntoInsercion):
    '''   SegunTipo        el apoyo principal en TipoDado.ColumnaX/Y (lo de siempre)
    '''   CentradoEnApoyos el centroide de pilotes del dado sobre el centroide de
    '''                    las columnas: reparto simétrico. Se aplica al agrupar.
    '''   Manual           el centroide de pilotes en (CentroManual_X, CentroManual_Y) globales
    ''' </summary>
    <OptionalField> Public ModoInsercion As eInsercionDado = eInsercionDado.SegunTipo
    ''' <summary>Posición global [m] del centroide de pilotes del dado (modo Manual).</summary>
    <OptionalField> Public CentroManual_X As Double
    <OptionalField> Public CentroManual_Y As Double

    ''' <summary>True si el dado recibe más de un apoyo.</summary>
    Public Function EsCombinado() As Boolean
        Return ApoyosAgrupados IsNot Nothing AndAlso ApoyosAgrupados.Count > 0
    End Function

    ''' <summary>"J1 + J2 + J3" para la tabla y los reportes.</summary>
    Public Function EtiquetaApoyos() As String
        If Not EsCombinado() Then Return JointLabel
        Return JointLabel & " + " & String.Join(" + ", ApoyosAgrupados.Select(Function(a) a.JointLabel))
    End Function

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If ApoyosAgrupados Is Nothing Then ApoyosAgrupados = New List(Of ApoyoAgrupado)
        If NombreTipoPila Is Nothing Then NombreTipoPila = ""
        If MotivoPendiente Is Nothing Then MotivoPendiente = ""
        If Combo_Gob_Servicio Is Nothing Then Combo_Gob_Servicio = ""
        If Combo_Gob_Flexo Is Nothing Then Combo_Gob_Flexo = ""
        If Pilas Is Nothing Then Pilas = New List(Of Elemento_Pila)
        If Combo_Gob_Lateral Is Nothing Then Combo_Gob_Lateral = ""
        If JointLabel Is Nothing Then JointLabel = ""
        If NombreTipoDado Is Nothing Then NombreTipoDado = ""
        If Combinaciones Is Nothing Then Combinaciones = New List(Of CombinacionDado)
        If Combo_Gob_Compresion Is Nothing Then Combo_Gob_Compresion = ""
        If Combo_Gob_Traccion Is Nothing Then Combo_Gob_Traccion = ""
    End Sub

End Class

''' <summary>
''' Combinación de carga de un apoyo con pilotes. Convención: FZ > 0 =
''' compresión sobre el apoyo (coincidente con Joint Reactions de ETABS).
''' MX, MY, VX, VY en ejes globales del modelo.
''' </summary>
<Serializable>
Public Class CombinacionDado

    Public Property LoadCase As String = ""
    Public Property FZ As Double
    Public Property MX As Double
    Public Property MY As Double
    Public Property VX As Double
    Public Property VY As Double

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If LoadCase Is Nothing Then LoadCase = ""
    End Sub

End Class

''' <summary>
''' Apoyo de ETABS que descansa sobre el dado de otro apoyo (dado combinado).
''' Guarda lo mismo que identifica y carga un apoyo: etiqueta, origen,
''' coordenadas, orientación y tamaño de su columna, y sus combinaciones.
''' Se crea al agrupar (Dado → ApoyoAgrupado) y se deshace al desagrupar.
''' </summary>
<Serializable>
Public Class ApoyoAgrupado

    Public JointLabel As String = ""
    Public SourceType As String = ""
    Public SourceName As String = ""
    Public X_Global As Double
    Public Y_Global As Double
    Public Z_Base As Double

    ''' <summary>Orientación real de su columna [°] (ver Dado.AnguloColumna).</summary>
    Public AnguloColumna As Double

    ''' <summary>Lados de su columna [m]; 0 = los del TipoDado (LadoColumna_X/Y).</summary>
    Public LadoColumna_X As Double
    Public LadoColumna_Y As Double

    ''' <summary>Tipo de dado que tenía antes de agruparse (se restaura al desagrupar).</summary>
    Public NombreTipoDadoPrevio As String = ""
    <OptionalField> Public NombreTipoPilaPrevio As String = ""

    ''' <summary>Combinaciones de ETABS del apoyo (FZ > 0 = compresión).</summary>
    Public Combinaciones As New List(Of CombinacionDado)

    ''' <summary>Combinación con ese nombre, o Nothing si este apoyo no la trae.</summary>
    Public Function BuscarCombinacion(loadCase As String) As CombinacionDado
        If Combinaciones Is Nothing OrElse loadCase Is Nothing Then Return Nothing
        Return Combinaciones.FirstOrDefault(Function(c) String.Equals(c.LoadCase, loadCase, StringComparison.OrdinalIgnoreCase))
    End Function

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If JointLabel Is Nothing Then JointLabel = ""
        If SourceType Is Nothing Then SourceType = ""
        If SourceName Is Nothing Then SourceName = ""
        If Combinaciones Is Nothing Then Combinaciones = New List(Of CombinacionDado)
    End Sub

End Class

''' <summary>Cómo se ubica el dado respecto a sus apoyos (Dado.ModoInsercion).</summary>
Public Enum eInsercionDado
    SegunTipo = 0
    CentradoEnApoyos = 1
    Manual = 2
End Enum
