Imports ARCO.LaboratorioEB

''' <summary>
''' Lectura de los muros EN ALTURA: índices por muro × piso (para ver saltos y bajos entre
''' pisos) y derivas por piso calculadas de los desplazamientos de ETABS.
''' Una sola definición de "salto" y del índice de EB para la planta (alzado con barras) y
''' el dashboard (mapa de calor). Sin UI: cubierto por ARCO.Tests/MurosAlturaServiceTests.
''' </summary>
Public NotInheritable Class MurosAlturaService
    Private Sub New()
    End Sub

    ''' <summary>Cambio relativo respecto al piso de abajo que se marca como salto (▲/▼).</summary>
    Public Const SALTO_RELATIVO As Double = 0.3
    ''' <summary>Los C/D se recortan a este valor para comparar (un 9.9 no es "más salto" que un 2.5).</summary>
    Public Const ESCALA_MAX_CD As Double = 2.0
    ''' <summary>Deriva máxima de NSR-10 A.6.4.1 para estructuras de concreto reforzado.</summary>
    Public Const DERIVA_LIMITE As Double = 0.01

    ''' <summary>
    ''' Límites de deriva del proyecto. Por defecto los de NSR-10 A.6.4.1; el ingeniero puede cambiarlos
    ''' (reporte inicial → Derivas) si hizo un análisis adicional, y el reporte lo dice. Para decidir o
    ''' dibujar usar De(cm), no DERIVA_LIMITE. El fisurado se compara con la deriva SIN el factor 0.7.
    ''' </summary>
    Public Class LimitesDeriva
        Public Property Elastico As Double = DERIVA_LIMITE
        ''' <summary>0 = automático: elástico / 0.7 (A.6.4.1.2).</summary>
        Public Property FisuradoPropio As Double
        Public Property Sustento As String = ""

        Public ReadOnly Property Fisurado As Double
            Get
                Return If(FisuradoPropio > 0, FisuradoPropio, Elastico / InformeEstadoMurosRedaccion.FACTOR_FISURADO)
            End Get
        End Property

        Public ReadOnly Property ElasticoAjustado As Boolean
            Get
                Return Math.Abs(Elastico - DERIVA_LIMITE) > 0.000001
            End Get
        End Property

        Public Shared Function De(cm As cMuros) As LimitesDeriva
            If cm Is Nothing Then Return New LimitesDeriva()
            cm.AsegurarCondicionesProyecto()
            Return New LimitesDeriva With {.Elastico = CDbl(CDec(cm.Opt_Deriva_Limite)),
                                           .FisuradoPropio = CDbl(CDec(cm.Opt_Deriva_Limite_Fis)),
                                           .Sustento = If(cm.Opt_Deriva_Sustento, "").Trim()}
        End Function

        ''' <summary>Guarda en el proyecto. Un fisurado igual (a 0.01 %) al elástico / 0.7 queda en automático.</summary>
        Public Sub Guardar(cm As cMuros)
            If cm Is Nothing Then Return
            cm.Opt_Deriva_Limite = CSng(Elastico)
            Dim auto = Elastico / InformeEstadoMurosRedaccion.FACTOR_FISURADO
            cm.Opt_Deriva_Limite_Fis = If(FisuradoPropio <= 0 OrElse Math.Abs(FisuradoPropio - auto) < 0.00006, 0, CSng(FisuradoPropio))
            cm.Opt_Deriva_Sustento = If(Sustento, "").Trim()
        End Sub
    End Class

    Public Enum eIndice
        Flexo        ' factor definitivo de flexo-compresión (MurosResumenService.FlexoDefinitivoSeccion)
        Cortante     ' F_Cortante
        EB           ' Ash colocado / requerido de los EB que se requieren
        Peor         ' mín(flexo, cortante): el mismo "peor C/D" de la planta
    End Enum

    Public Structure Celda
        Public Valor As Double          ' C/D; NaN = sin dato
        Public NoRequiere As Boolean    ' solo EB: no requiere elemento de borde
        Public HaySeccion As Boolean    ' el muro tiene sección en ese piso
        Public Salto As Integer         ' +1 sube / −1 baja ≥ SALTO_RELATIVO respecto al piso de abajo; 0 si no
        Public ReadOnly Property Valido As Boolean
            Get
                Return HaySeccion AndAlso Not NoRequiere AndAlso Not Double.IsNaN(Valor)
            End Get
        End Property
        Public ReadOnly Property NoCumple As Boolean
            Get
                Return Valido AndAlso Math.Round(Valor, 2) < Funciones_00_Varias.UMBRAL_CD
            End Get
        End Property
    End Structure

    Public Class PisoAltura
        Public Nombre As String
        Public ZBot As Double
        Public ZTop As Double
        Public ReadOnly Property Altura As Double
            Get
                Return ZTop - ZBot
            End Get
        End Property
    End Class

    Public Class MatrizAltura
        Public Indice As eIndice
        Public Pisos As New List(Of PisoAltura)    ' de abajo hacia arriba
        Public Muros As New List(Of Muro)
        Public Celdas As Celda(,)                  ' (muro, piso)

        Public Function Contar(cond As Func(Of Celda, Boolean)) As Integer
            Dim n = 0
            If Celdas Is Nothing Then Return 0
            For i = 0 To Muros.Count - 1
                For j = 0 To Pisos.Count - 1
                    If cond(Celdas(i, j)) Then n += 1
                Next
            Next
            Return n
        End Function
    End Class

    ' ── Índices por sección ──────────────────────────────────────────────

    Public Shared Function RequiereEB(sec As SeccionMuro) As Boolean
        If sec Is Nothing Then Return False
        Return sec.Req_EB_I_Top_NoEsp OrElse sec.Req_EB_I_Top_Esp OrElse sec.Req_EB_I_Bot_NoEsp OrElse sec.Req_EB_I_Bot_Esp OrElse
               sec.Req_EB_D_Top_NoEsp OrElse sec.Req_EB_D_Top_Esp OrElse sec.Req_EB_D_Bot_NoEsp OrElse sec.Req_EB_D_Bot_Esp
    End Function

    ''' <summary>C/D de EB de la sección (Ash y largo, peor extremo): MurosEBPlantaService.IndiceSeccion.</summary>
    Public Shared Function FactorEB(sec As SeccionMuro) As Double
        Return MurosEBPlantaService.IndiceSeccion(sec)
    End Function

    Public Shared Function Indice(sec As SeccionMuro, tipo As eIndice) As Celda
        Dim c As New Celda With {.Valor = Double.NaN, .HaySeccion = sec IsNot Nothing}
        If sec Is Nothing Then Return c
        Dim fx = MurosResumenService.FlexoDefinitivoSeccion(sec)
        Dim fv = If(sec.F_Cortante > 0 AndAlso sec.F_Cortante < 99, CDbl(sec.F_Cortante), Double.NaN)
        Select Case tipo
            Case eIndice.Flexo : c.Valor = fx
            Case eIndice.Cortante : c.Valor = fv
            Case eIndice.EB
                If RequiereEB(sec) Then c.Valor = FactorEB(sec) Else c.NoRequiere = True
            Case Else
                If Double.IsNaN(fx) Then
                    c.Valor = fv
                ElseIf Double.IsNaN(fv) Then
                    c.Valor = fx
                Else
                    c.Valor = Math.Min(fx, fv)
                End If
        End Select
        Return c
    End Function

    ''' <summary>+1 si sube, −1 si baja (≥ SALTO_RELATIVO, con los C/D recortados a ESCALA_MAX_CD); 0 si no o sin dato.</summary>
    Public Shared Function Salto(actual As Double, abajo As Double) As Integer
        If Double.IsNaN(actual) OrElse Double.IsNaN(abajo) OrElse actual < 0 OrElse abajo < 0 Then Return 0
        Dim a = Math.Min(actual, ESCALA_MAX_CD), b = Math.Min(abajo, ESCALA_MAX_CD)
        Dim d = (a - b) / Math.Max(b, 0.1)
        If d >= SALTO_RELATIVO - 0.0000001 Then Return 1
        If d <= -SALTO_RELATIVO + 0.0000001 Then Return -1
        Return 0
    End Function

    ' ── Matriz muro × piso ───────────────────────────────────────────────

    ''' <summary>Pisos con muros, de abajo hacia arriba (cota inferior mínima y superior máxima de cada nombre).</summary>
    Public Shared Function Pisos(muros As IEnumerable(Of Muro)) As List(Of PisoAltura)
        Dim d As New Dictionary(Of String, PisoAltura)(StringComparer.OrdinalIgnoreCase)
        For Each m In If(muros, Enumerable.Empty(Of Muro)())
            If m?.Lista_Secciones Is Nothing Then Continue For
            For Each s In m.Lista_Secciones
                If s Is Nothing OrElse String.IsNullOrWhiteSpace(s.Piso) Then Continue For
                Dim p As PisoAltura = Nothing
                If Not d.TryGetValue(s.Piso, p) Then
                    d(s.Piso) = New PisoAltura With {.Nombre = s.Piso, .ZBot = s.Coor_Z_Bot, .ZTop = s.Coor_Z_Top}
                Else
                    p.ZBot = Math.Min(p.ZBot, s.Coor_Z_Bot) : p.ZTop = Math.Max(p.ZTop, s.Coor_Z_Top)
                End If
            Next
        Next
        Return d.Values.OrderBy(Function(p) p.ZBot).ThenBy(Function(p) p.ZTop).ToList()
    End Function

    ''' <summary>
    ''' Índice de cada muro en cada piso. Los muros van por dirección (X, luego Y) y etiqueta.
    ''' El salto se mide contra el piso de abajo DEL MISMO MURO que tenga dato.
    ''' </summary>
    Public Shared Function Matriz(muros As IEnumerable(Of Muro), tipo As eIndice,
                                  Optional soloDireccion As eNumeradores.eDireccion? = Nothing) As MatrizAltura
        Dim lista = If(muros, Enumerable.Empty(Of Muro)()).
                    Where(Function(m) m?.Lista_Secciones IsNot Nothing AndAlso m.Lista_Secciones.Any(Function(s) s IsNot Nothing)).
                    Where(Function(m) Not soloDireccion.HasValue OrElse m.Direccion = soloDireccion.Value).
                    OrderBy(Function(m) CInt(m.Direccion)).ThenBy(Function(m) If(m.Label, m.Name), New ComparadorNatural()).ToList()
        Dim r As New MatrizAltura With {.Indice = tipo, .Muros = lista, .Pisos = Pisos(lista)}
        ReDim r.Celdas(Math.Max(lista.Count, 1) - 1, Math.Max(r.Pisos.Count, 1) - 1)
        For i = 0 To lista.Count - 1
            Dim m = lista(i)
            Dim prev As Double = Double.NaN
            For j = 0 To r.Pisos.Count - 1
                Dim nombre = r.Pisos(j).Nombre
                Dim sec = m.Lista_Secciones.FirstOrDefault(Function(s) s IsNot Nothing AndAlso String.Equals(s.Piso, nombre, StringComparison.OrdinalIgnoreCase))
                Dim c = Indice(sec, tipo)
                If c.Valido Then
                    c.Salto = Salto(c.Valor, prev)
                    prev = c.Valor
                End If
                r.Celdas(i, j) = c
            Next
        Next
        Return r
    End Function

    ''' <summary>Orden natural de etiquetas: MW2 antes que MW10.</summary>
    Private Class ComparadorNatural
        Implements IComparer(Of String)
        Public Function Compare(a As String, b As String) As Integer Implements IComparer(Of String).Compare
            Dim ra = System.Text.RegularExpressions.Regex.Split(If(a, ""), "(\d+)")
            Dim rb = System.Text.RegularExpressions.Regex.Split(If(b, ""), "(\d+)")
            For k = 0 To Math.Min(ra.Length, rb.Length) - 1
                Dim na As Long, nb As Long
                Dim c As Integer
                If Long.TryParse(ra(k), na) AndAlso Long.TryParse(rb(k), nb) Then
                    c = na.CompareTo(nb)
                Else
                    c = String.Compare(ra(k), rb(k), StringComparison.OrdinalIgnoreCase)
                End If
                If c <> 0 Then Return c
            Next
            Return ra.Length.CompareTo(rb.Length)
        End Function
    End Class

    ' ── Derivas por piso desde los desplazamientos ───────────────────────

    Public Class DerivaPiso
        Public Piso As String
        Public ZTop As Double
        Public Altura As Double
        Public Deriva As Double         ' adimensional (0.01 = 1 %)
        Public Caso As String           ' caso que gobierna en ese piso
    End Class

    ''' <summary>
    ''' Deriva de cada piso en una dirección, envolvente de todos los casos de la tabla:
    ''' · desplazamientos: (U(piso) − U(piso de abajo)) / h, con el piso de abajo según el orden de
    '''   ETABS y h de las cotas de los muros; el piso más bajo de la tabla descansa en U = 0;
    ''' · Story Drifts: el valor de la tabla.
    ''' Pisos sin dato o sin altura se omiten (no se inventan).
    ''' </summary>
    Public Shared Function Derivas(t As TablaDesplazLab, dir As String, pisos As IList(Of PisoAltura),
                                   Optional caso As String = Nothing) As List(Of DerivaPiso)
        Dim l As New List(Of DerivaPiso)
        If t Is Nothing OrElse pisos Is Nothing Then Return l
        Dim casos = t.Casos(dir)
        If Not String.IsNullOrEmpty(caso) Then casos = casos.Where(Function(c) String.Equals(c, caso, StringComparison.OrdinalIgnoreCase)).ToList()
        For Each p In pisos
            If p.Altura <= 0 Then Continue For
            Dim iTab = t.PisosOrden.FindIndex(Function(x) String.Equals(x, p.Nombre, StringComparison.OrdinalIgnoreCase))
            If iTab < 0 Then Continue For
            Dim abajo = If(iTab + 1 < t.PisosOrden.Count, t.PisosOrden(iTab + 1), Nothing)
            Dim mejor = Double.NaN, gob As String = Nothing
            For Each c In casos
                Dim d As Double
                If t.Magnitud = MagnitudTablaDesplaz.DerivaEntrepiso Then
                    d = t.Valor(c, dir, p.Nombre)
                Else
                    Dim u = t.Valor(c, dir, p.Nombre)
                    Dim ub = If(abajo Is Nothing, 0.0, t.Valor(c, dir, abajo))
                    d = Math.Abs(u - ub) / p.Altura
                End If
                If Not Double.IsNaN(d) AndAlso (Double.IsNaN(mejor) OrElse d > mejor) Then mejor = d : gob = c
            Next
            If Not Double.IsNaN(mejor) Then l.Add(New DerivaPiso With {.Piso = p.Nombre, .ZTop = p.ZTop, .Altura = p.Altura, .Deriva = mejor, .Caso = gob})
        Next
        Return l
    End Function

End Class
