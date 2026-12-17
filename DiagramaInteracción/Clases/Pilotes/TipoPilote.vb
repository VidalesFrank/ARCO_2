Imports System.Runtime.Serialization

''' <summary>
''' Catálogo de tipos de pilote disponibles en el proyecto. Un TipoPilote es
''' una especificación reutilizable (diámetro, longitud, capacidad admisible)
''' que luego las PilotePosicion dentro de cada TipoDado referencian por nombre.
'''
''' Los micropilotes caen aquí como un eTipoPilote más: la diferencia práctica
''' es que su Qt_Admisible suele ser > 0 (resisten tracción significativa)
''' mientras que un pilote convencional en compresión-solamente tiene Qt = 0.
''' </summary>
<Serializable>
Public Class TipoPilote

    ''' <summary>Nombre único del tipo. Clave para referencia por nombre.</summary>
    Public Property Nombre As String = ""

    Public Property Tipo As eTipoPilote = eTipoPilote.Perforado

    ''' <summary>Diámetro del pilote [m].</summary>
    Public Property Diametro As Double = 0.6

    ''' <summary>Longitud total empotrada en terreno [m].</summary>
    Public Property Longitud As Double = 10.0

    ''' <summary>Capacidad admisible a compresión por pilote [kN]. Servicio.</summary>
    Public Property Qc_Admisible As Double = 1000.0

    ''' <summary>
    ''' Capacidad admisible a tracción por pilote [kN]. Para pilote convencional
    ''' típicamente 0; para micropilotes y pilotes con conexión a tracción, > 0.
    ''' </summary>
    Public Property Qt_Admisible As Double = 0.0

    ''' <summary>
    ''' Capacidad admisible lateral por pilote [kN] (estudio de suelos). Se compara
    ''' con el cortante horizontal por pilote (PiloteService.EvaluarDado). 0 = no se chequea.
    ''' </summary>
    Public Property Qlat_Admisible As Double = 0.0

    ' ── Materiales y refuerzo longitudinal ────────────────────────
    ' Van como fields (no Property) para que <OptionalField> aplique y así
    ' agregar campos adicionales a este tipo sobreviva deserializaciones viejas.
    <OptionalField> Public Fc As Double = 21.0
    <OptionalField> Public Fy As Double = 420.0
    <OptionalField> Public NumBarras_Long As Integer = 6
    <OptionalField> Public Diametro_Barra_Long As String = "#5"
    ''' <summary>Del borde al CENTRO de la barra longitudinal [m] (igual que en Pilas).</summary>
    <OptionalField> Public Recubrimiento As Double = 0.075

    ' ── Refuerzo (desde 2026-12-17 se edita en el catálogo) ───────
    ''' <summary>Barra del estribo o espiral.</summary>
    <OptionalField> Public Barra_Transversal As String = "#3"
    ''' <summary>Separación del estribo o paso de la espiral [m]. 0 = sin refuerzo transversal.</summary>
    <OptionalField> Public Separacion_Transversal As Double = 0
    ''' <summary>Espiral (φc 0.75, 0.85·P₀) en vez de estribos cerrados (0.65, 0.80·P₀).</summary>
    <OptionalField> Public EsEspiral As Boolean = False
    ''' <summary>
    ''' True = nadie ha confirmado el refuerzo: no se hacen los chequeos
    ''' estructurales y el apoyo queda pendiente. Hasta 2026-12-17 el catálogo no
    ''' mostraba el refuerzo y se calculaba con 6#5 y f'c = 21 para todos; por eso
    ''' un .esm anterior se abre "por definir" (OnDeserializing).
    ''' </summary>
    <OptionalField> Public RefuerzoPorDefinir As Boolean = False

    ' ── Solo tipo Pila ────────────────────────────────────────────
    ''' <summary>Diámetro de la campana [m]. 0 = sin campana (el del fuste).</summary>
    <OptionalField> Public DiametroCampana As Double
    ''' <summary>Esfuerzo admisible en la punta, condición estática [kN/m²].</summary>
    <OptionalField> Public EsfAdm_Estatico As Double
    ''' <summary>Esfuerzo admisible en la punta, condición dinámica [kN/m²].</summary>
    <OptionalField> Public EsfAdm_Dinamico As Double
    ''' <summary>Fricción lateral admisible [kN/m²].</summary>
    <OptionalField> Public Esf_Friccion As Double

    Public Function EsPila() As Boolean
        Return Tipo = eTipoPilote.Pila
    End Function

    ''' <summary>Ast / Ag del fuste [%]; 0 si falta un dato.</summary>
    Public Function CuantiaPct() As Double
        If Diametro <= 0 OrElse NumBarras_Long <= 0 OrElse String.IsNullOrEmpty(Diametro_Barra_Long) Then Return 0
        Dim ag = Math.PI * (Diametro * 1000.0) ^ 2 / 4.0
        Return 100.0 * NumBarras_Long * Funciones_00_Varias.AreaRefuerzo(Diametro_Barra_Long) / ag
    End Function

    <OnDeserializing>
    Private Sub OnDeserializing(ctx As StreamingContext)
        ' Los .esm sin estos campos conservan lo que se ponga aquí.
        RefuerzoPorDefinir = True
        Fc = 21.0
        Fy = 420.0
        NumBarras_Long = 6
        Recubrimiento = 0.075
    End Sub

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If Nombre Is Nothing Then Nombre = ""
        If Diametro <= 0 Then Diametro = 0.6
        If Longitud <= 0 Then Longitud = 10.0
        If Qc_Admisible <= 0 Then Qc_Admisible = 1000.0
        If Diametro_Barra_Long Is Nothing Then Diametro_Barra_Long = "#5"
        If Barra_Transversal Is Nothing Then Barra_Transversal = "#3"
    End Sub

    Public Overrides Function ToString() As String
        If EsPila() Then Return $"{Nombre} · Pila Ø{Diametro:0.00} m"
        Return $"{Nombre} · Ø{Diametro * 1000:0}mm · Qc={Qc_Admisible:0} kN"
    End Function

End Class

Public Enum eTipoPilote
    Perforado = 0
    Hincado = 1
    Micropilote = 2
    ''' <summary>Pila: además de lo del pilote, la revisión completa del módulo de Pilas.</summary>
    Pila = 3
End Enum
