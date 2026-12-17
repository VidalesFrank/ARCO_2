Imports System.Runtime.Serialization

''' <summary>
''' Plantilla de un cabezal (dado) de pilotes. Es el "patrón" al estilo
''' SeccionMuro.S_Patron: una sola instancia se referencia por nombre desde
''' múltiples Dado (uno por apoyo), eliminando duplicación de datos.
'''
''' Guarda la geometría de planta como una lista arbitraria de vértices
''' (soporta pentágonos, hexágonos, formas en L, etc.) y los pilotes como
''' una lista de posiciones en coordenadas locales. El origen local está en
''' el centroide del polígono.
''' </summary>
<Serializable>
Public Class TipoDado

    ''' <summary>Nombre único del tipo. Clave para referencia por nombre.</summary>
    Public Property Nombre As String = ""

    ''' <summary>Descripción opcional (uso, criterio de diseño, etc.).</summary>
    Public Property Descripcion As String = ""

    ''' <summary>
    ''' Vértices del polígono de planta del dado, en coordenadas locales [m].
    ''' Orden CCW para que las áreas salgan positivas.
    ''' </summary>
    Public Property Poligono As New List(Of Punto2D)

    ''' <summary>Espesor (altura) del dado [m].</summary>
    Public Property Espesor As Double = 0.8

    ''' <summary>Recubrimiento desde borde a cara de pilote [m].</summary>
    Public Property Recubrimiento As Double = 0.075

    ''' <summary>Pilotes contenidos en el dado.</summary>
    Public Property Pilotes As New List(Of PilotePosicion)

    ''' <summary>Separación mínima requerida entre pilotes (múltiplo de d).</summary>
    Public Property FactorSeparacionMinima As Double = 3.0

    ''' <summary>fc del concreto del dado [MPa].</summary>
    Public Property Fc As Double = 21.0

    ''' <summary>fy del acero del dado [MPa].</summary>
    Public Property Fy As Double = 420.0

    ''' <summary>
    ''' Lado en X del área de carga arriba del dado (columna o pedestal) [m].
    ''' Define el nodo superior CCC del modelo puntal-tensor (NSR-10 C.23).
    ''' </summary>
    <OptionalField> Public LadoColumna_X As Double = 0.4

    ''' <summary>Lado en Y del área de carga arriba del dado [m].</summary>
    <OptionalField> Public LadoColumna_Y As Double = 0.4

    ''' <summary>
    ''' Posición del centro de la columna en coordenadas LOCALES del dado [m]
    ''' (el origen local es el centroide del polígono). 0,0 = columna en el
    ''' centroide, que es lo que se suponía antes del 2026-12-14. En dados
    ''' irregulares (L, medianeros, asimétricos) la columna no queda en el
    ''' centroide del grupo de pilotes y aparece el momento P·e.
    ''' El apoyo de ETABS (Dado.X_Global/Y_Global) es este punto.
    ''' </summary>
    <OptionalField> Public ColumnaX As Double

    ''' <summary>Ver ColumnaX.</summary>
    <OptionalField> Public ColumnaY As Double

    ''' <summary>
    ''' Factor βs de resistencia de puntales (NSR-10 C.23.3.3).
    ''' Valores típicos: 1.00 prismático, 0.75 botella con refuerzo transversal,
    ''' 0.60·λ botella sin refuerzo. Default 0.75 (caso usual en dados con
    ''' mallas transversales distribuidas).
    ''' </summary>
    <OptionalField> Public Beta_Puntal As Double = 0.75

    ' ── Refuerzo inferior del dado (tensores del STM) ─────────────
    ' Estos campos son el acero BASE; el ADICIONAL va en NumBarrasAd_*. Todo chequeo
    ' usa el total: AsTotal(superior, lado), no NumBarras_* directamente.
    ''' <summary>Nº de barras inferiores en dirección X (toda la cara inferior).</summary>
    <OptionalField> Public NumBarras_Inf_X As Integer = 0

    ''' <summary>Diámetro de las barras inferiores en X (nomenclatura ARCO: "#4", "#5", …).</summary>
    <OptionalField> Public Diametro_Barras_Inf_X As String = "#5"

    ''' <summary>Nº de barras inferiores en dirección Y.</summary>
    <OptionalField> Public NumBarras_Inf_Y As Integer = 0

    ''' <summary>Diámetro de las barras inferiores en Y.</summary>
    <OptionalField> Public Diametro_Barras_Inf_Y As String = "#5"

    ' ── Refuerzo superior del dado (cara expuesta) ────────────────
    <OptionalField> Public NumBarras_Sup_X As Integer = 0
    <OptionalField> Public Diametro_Barras_Sup_X As String = "#5"
    <OptionalField> Public NumBarras_Sup_Y As Integer = 0
    <OptionalField> Public Diametro_Barras_Sup_Y As String = "#5"

    ' ── Acero adicional (desde 2026-12-17) ────────────────────────
    ' Mismo significado de X/Y que la base. 0 barras = sin adicional (.esm viejos).
    <OptionalField> Public NumBarrasAd_Inf_X As Integer = 0
    <OptionalField> Public Diametro_BarrasAd_Inf_X As String = "#5"
    <OptionalField> Public NumBarrasAd_Inf_Y As Integer = 0
    <OptionalField> Public Diametro_BarrasAd_Inf_Y As String = "#5"
    <OptionalField> Public NumBarrasAd_Sup_X As Integer = 0
    <OptionalField> Public Diametro_BarrasAd_Sup_X As String = "#5"
    <OptionalField> Public NumBarrasAd_Sup_Y As Integer = 0
    <OptionalField> Public Diametro_BarrasAd_Sup_Y As String = "#5"

    ''' <summary>
    ''' Grupos de barras (base y adicional) de una cara. lado = "X" o "Y": lado a lo
    ''' largo del cual se REPARTEN; las barras "X" son paralelas al eje Y.
    ''' Omite los grupos sin barras.
    ''' </summary>
    Public Function GruposBarras(superior As Boolean, lado As String) As List(Of GrupoBarrasDado)
        Dim b, a As GrupoBarrasDado
        If superior Then
            If lado = "X" Then
                b = New GrupoBarrasDado(NumBarras_Sup_X, Diametro_Barras_Sup_X, False)
                a = New GrupoBarrasDado(NumBarrasAd_Sup_X, Diametro_BarrasAd_Sup_X, True)
            Else
                b = New GrupoBarrasDado(NumBarras_Sup_Y, Diametro_Barras_Sup_Y, False)
                a = New GrupoBarrasDado(NumBarrasAd_Sup_Y, Diametro_BarrasAd_Sup_Y, True)
            End If
        Else
            If lado = "X" Then
                b = New GrupoBarrasDado(NumBarras_Inf_X, Diametro_Barras_Inf_X, False)
                a = New GrupoBarrasDado(NumBarrasAd_Inf_X, Diametro_BarrasAd_Inf_X, True)
            Else
                b = New GrupoBarrasDado(NumBarras_Inf_Y, Diametro_Barras_Inf_Y, False)
                a = New GrupoBarrasDado(NumBarrasAd_Inf_Y, Diametro_BarrasAd_Inf_Y, True)
            End If
        End If
        Return {b, a}.Where(Function(g) g.N > 0).ToList()
    End Function

    ''' <summary>As total de la cara, base + adicional [cm²]. Es el que usa todo el diseño.</summary>
    Public Function AsTotal(superior As Boolean, lado As String) As Double
        Return GruposBarras(superior, lado).Sum(Function(g) g.As_cm2)
    End Function

    ''' <summary>"20 × #6 + 10 × #5"; "" si no hay barras.</summary>
    Public Function TextoRefuerzo(superior As Boolean, lado As String) As String
        Return String.Join(" + ", GruposBarras(superior, lado).Select(Function(g) $"{g.N} × {g.Barra}"))
    End Function

    ' ── Estribos / confinamiento ──────────────────────────────────
    ''' <summary>Diámetro de la barra del estribo (típicamente #3 o #4).</summary>
    <OptionalField> Public Diametro_Estribos As String = "#3"

    ''' <summary>Separación vertical entre estribos [m].</summary>
    <OptionalField> Public Separacion_Estribos As Double = 0.20

    ''' <summary>Nº de ramas verticales del estribo (en el plano paralelo a Y, corte X-X).</summary>
    <OptionalField> Public Ramas_Estribos_V As Integer = 2

    ''' <summary>Nº de ramas horizontales del estribo (en el plano paralelo a X, corte Y-Y).</summary>
    <OptionalField> Public Ramas_Estribos_H As Integer = 2

    ' ── Refuerzo lateral (caras verticales, NSR-10 C.14.3 dados profundos) ─
    ''' <summary>Nº de barras laterales en la cara perpendicular a X (en el alzado Y-Y).</summary>
    <OptionalField> Public NumBarras_Lat_X As Integer = 0

    ''' <summary>Nº de barras laterales en la cara perpendicular a Y (en el alzado X-X).</summary>
    <OptionalField> Public NumBarras_Lat_Y As Integer = 0

    ''' <summary>Diámetro de las barras laterales.</summary>
    <OptionalField> Public Diametro_Barras_Lat As String = "#4"

    ' ── Recubrimientos diferenciados ─────────────────────────────
    ' Reemplazan al campo Recubrimiento (ambiguo, se usaba como inf/sup/lat
    ' indistintamente). El viejo campo queda como semilla en OnDeserialized.
    ' Sentinela -1 → "aún no migrado desde Recubrimiento".
    <OptionalField> Public Recub_Inf As Double = -1
    <OptionalField> Public Recub_Sup As Double = -1
    <OptionalField> Public Recub_Lat As Double = -1

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If Nombre Is Nothing Then Nombre = ""
        If Descripcion Is Nothing Then Descripcion = ""
        If Poligono Is Nothing Then Poligono = New List(Of Punto2D)
        If Pilotes Is Nothing Then Pilotes = New List(Of PilotePosicion)
        If Espesor <= 0 Then Espesor = 0.8
        If FactorSeparacionMinima <= 0 Then FactorSeparacionMinima = 3.0
        If LadoColumna_X <= 0 Then LadoColumna_X = 0.4
        If LadoColumna_Y <= 0 Then LadoColumna_Y = 0.4
        If Beta_Puntal <= 0 Then Beta_Puntal = 0.75
        If Diametro_Barras_Inf_X Is Nothing Then Diametro_Barras_Inf_X = "#5"
        If Diametro_Barras_Inf_Y Is Nothing Then Diametro_Barras_Inf_Y = "#5"
        If Diametro_Barras_Sup_X Is Nothing Then Diametro_Barras_Sup_X = "#5"
        If Diametro_Barras_Sup_Y Is Nothing Then Diametro_Barras_Sup_Y = "#5"
        If Diametro_BarrasAd_Inf_X Is Nothing Then Diametro_BarrasAd_Inf_X = "#5"
        If Diametro_BarrasAd_Inf_Y Is Nothing Then Diametro_BarrasAd_Inf_Y = "#5"
        If Diametro_BarrasAd_Sup_X Is Nothing Then Diametro_BarrasAd_Sup_X = "#5"
        If Diametro_BarrasAd_Sup_Y Is Nothing Then Diametro_BarrasAd_Sup_Y = "#5"
        If Diametro_Estribos Is Nothing Then Diametro_Estribos = "#3"
        If Separacion_Estribos <= 0 Then Separacion_Estribos = 0.20
        If Ramas_Estribos_V <= 0 Then Ramas_Estribos_V = 2
        If Ramas_Estribos_H <= 0 Then Ramas_Estribos_H = 2
        If Diametro_Barras_Lat Is Nothing Then Diametro_Barras_Lat = "#4"
        ' Migración desde Recubrimiento único: siembra los tres si están en sentinela.
        If Recub_Inf < 0 Then Recub_Inf = If(Recubrimiento > 0, Recubrimiento, 0.075)
        If Recub_Sup < 0 Then Recub_Sup = If(Recubrimiento > 0, Recubrimiento, 0.075)
        If Recub_Lat < 0 Then Recub_Lat = If(Recubrimiento > 0, Recubrimiento, 0.075)
    End Sub

    ''' <summary>
    ''' Constructor: siembra los tres recubrimientos nuevos con el default del
    ''' viejo. Sin esto, instancias creadas con New() (no deserializadas) tendrían
    ''' Recub_* = -1 y OnDeserialized no corre.
    ''' </summary>
    Public Sub New()
        Recub_Inf = 0.075
        Recub_Sup = 0.075
        Recub_Lat = 0.075
    End Sub

    Public Overrides Function ToString() As String
        Return $"{Nombre} ({Pilotes.Count} pilotes)"
    End Function

End Class

''' <summary>Un grupo de barras iguales de una cara del dado (base o adicional).</summary>
Public Class GrupoBarrasDado
    Public ReadOnly N As Integer
    Public ReadOnly Barra As String
    Public ReadOnly EsAdicional As Boolean

    Public Sub New(n As Integer, barra As String, esAdicional As Boolean)
        Me.N = n
        Me.Barra = If(barra, "")
        Me.EsAdicional = esAdicional
    End Sub

    Public ReadOnly Property As_cm2 As Double
        Get
            Return N * Funciones_00_Varias.AreaRefuerzo(Barra) / 100.0
        End Get
    End Property
End Class

''' <summary>
''' Punto 2D serializable. No se usa System.Windows.Point o PointF porque
''' queremos que la clase quede libre de dependencias WPF/WinForms para que
''' los Services y las Classes puedan referenciarla sin cargar UI.
''' </summary>
<Serializable>
Public Class Punto2D

    Public Property X As Double
    Public Property Y As Double

    Public Sub New()
    End Sub

    Public Sub New(x As Double, y As Double)
        Me.X = x
        Me.Y = y
    End Sub

    Public Overrides Function ToString() As String
        Return $"({X:0.000}, {Y:0.000})"
    End Function

End Class
