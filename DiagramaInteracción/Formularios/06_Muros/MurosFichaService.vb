Imports ARCO.eNumeradores

' ════════════════════════════════════════════════════════════════════════════
'  MurosFichaService — "Ficha del edificio" y "Mapa ALR–cortante" del
'  dashboard de muros (Form_Graficos_Muros). Lógica pura, sin UI.
'
'  Mapa: un punto por muro, en su sección de BASE (menor Coor_Z_Bot):
'    x = ALR = Pmax_D / (f'c·Ag)          (ALR dinámico, con sismo; si no se
'                                           calculó, el gravitacional)
'    y = v/√f'c = Vu / (Acv·√f'c)          [Vu en MPa sobre √MPa]
'        Acv = Lw·tw de planos, Vu = máx |V2| de las combinaciones de diseño.
'    Color por relación de aspecto hw/lw (NSR-10 C.21.9.4.1: αc = 0.25 si
'    hw/lw ≤ 1.5, 0.17 si ≥ 2.0, interpolado entre ambos).
'  Líneas de referencia:
'    ALR 0.20 (moderado) y 0.35 (límite de muros de la empresa).
'    v/√f'c 0.083 (umbral de cuantías mínimas reducidas, FuncionCorteLimite),
'           0.17 (αc de muros esbeltos) y 0.62 = φ·0.83 con φ = 0.75 (tope de
'           Vn, C.21.9.4.4; mismo φ que usa FuncionCortante).
'
'  Altura del muro = máx(Coor_Z_Top) − mín(Coor_Z_Bot). OJO: Muro.Hw guarda la
'  COTA superior absoluta (Form_06_PagMuros), que solo es la altura si la base
'  está en Z = 0.
' ════════════════════════════════════════════════════════════════════════════
Public Module MurosFichaService

    ' Valores de la empresa; cada proyecto puede cambiarlos (cMuros.Opt_ALR_*). Para decidir o
    ' dibujar usar LimitesALR.De(cm), no estas constantes.
    Public Const ALR_MODERADO_DEF As Single = 0.2F
    Public Const ALR_ALERTA_DEF As Single = 0.25F
    Public Const ALR_LIMITE_DEF As Single = 0.35F

    ''' <summary>Límites de ALR del proyecto (fracciones de f'c·Ag).</summary>
    Public Class LimitesALR
        Public Property Moderado As Double = CDbl(CDec(ALR_MODERADO_DEF))
        Public Property Alerta As Double = CDbl(CDec(ALR_ALERTA_DEF))
        Public Property Limite As Double = CDbl(CDec(ALR_LIMITE_DEF))

        Public Shared Function De(cm As cMuros) As LimitesALR
            If cm Is Nothing Then Return New LimitesALR()
            cm.AsegurarCondicionesProyecto()
            ' Por Decimal: 0.35F → 0.35 exacto, no 0.3499999940.
            Return New LimitesALR With {.Moderado = CDbl(CDec(cm.Opt_ALR_Moderado)), .Alerta = CDbl(CDec(cm.Opt_ALR_Alerta)),
                                        .Limite = CDbl(CDec(cm.Opt_ALR_Limite))}
        End Function
    End Class
    Public Const VNORM_CUANTIA_MIN As Double = 0.083
    Public Const VNORM_ALFA_C As Double = 0.17
    Public Const VNORM_TOPE As Double = 0.75 * 0.83

    Public Enum eEsbeltez
        Bajo          ' hw/lw ≤ 1.5
        Intermedio    ' 1.5 < hw/lw < 2.0
        Esbelto       ' hw/lw ≥ 2.0
    End Enum

    Public Class PuntoMapa
        Public Property Label As String
        Public Property Direccion As eDireccion
        Public Property ALR As Double
        Public Property VNorm As Double
        Public Property HwLw As Double
        Public Property Esbeltez As eEsbeltez
        Public Property Protagonico As Boolean
    End Class

    Public Class IndicadoresDireccion
        Public Property NMuros As Integer
        Public Property NProtagonicos As Integer
        Public Property Densidad As Double            ' fracción
        Public Property IM As Double                  ' densidad / pisos, fracción
        Public Property PctVProtagonicos As Double    ' fracción del cortante sísmico
        Public Property ALRMax As Double = Double.NaN
        Public Property ALRProm As Double = Double.NaN
        Public Property VNormMax As Double = Double.NaN
        Public Property NConEB As Integer             ' muros con algún elemento de borde requerido
        Public Property NCumplen As Integer           ' muros sin observaciones (MurosResumenService)
    End Class

    Public Class FichaEdificio
        Public Property NPisos As Integer
        Public Property AlturaMax As Double = Double.NaN    ' m
        Public Property FcMin As Double = Double.NaN        ' MPa, base
        Public Property FcMax As Double = Double.NaN
        Public Property X As New IndicadoresDireccion
        Public Property Y As New IndicadoresDireccion
        Public ReadOnly Property NMuros As Integer
            Get
                Return X.NMuros + Y.NMuros
            End Get
        End Property
    End Class

    ''' <summary>Sección de base del muro (menor Coor_Z_Bot); Nothing si no tiene.</summary>
    Public Function SeccionBase(m As Muro) As SeccionMuro
        If m Is Nothing OrElse m.Lista_Secciones Is Nothing OrElse m.Lista_Secciones.Count = 0 Then Return Nothing
        Return m.Lista_Secciones.Where(Function(s) s IsNot Nothing).OrderBy(Function(s) s.Coor_Z_Bot).FirstOrDefault()
    End Function

    ''' <summary>Altura real: máx Z superior − mín Z inferior. NaN si no hay datos.</summary>
    Public Function AlturaMuro(m As Muro) As Double
        If m Is Nothing OrElse m.Lista_Secciones Is Nothing OrElse m.Lista_Secciones.Count = 0 Then Return Double.NaN
        Dim h = m.Lista_Secciones.Max(Function(s) s.Coor_Z_Top) - m.Lista_Secciones.Min(Function(s) s.Coor_Z_Bot)
        Return If(h > 0, h, Double.NaN)
    End Function

    ''' <summary>Vu / (Acv·√f'c) con Vu en kN, Acv en m², f'c en MPa. NaN si falta algo.</summary>
    Public Function CortanteNormalizado(vu As Double, lw As Double, tw As Double, fc As Double) As Double
        Dim acv = lw * tw
        If acv <= 0 OrElse fc <= 0 OrElse vu <= 0 Then Return Double.NaN
        Return (vu / (acv * 1000.0)) / Math.Sqrt(fc)
    End Function

    Public Function ClasificarEsbeltez(hwLw As Double) As eEsbeltez
        If hwLw <= 1.5 Then Return eEsbeltez.Bajo
        If hwLw < 2.0 Then Return eEsbeltez.Intermedio
        Return eEsbeltez.Esbelto
    End Function

    ''' <summary>ALR para el mapa: el dinámico; si no se calculó, el gravitacional; NaN si ninguno.</summary>
    Public Function ALRMapa(m As Muro) As Double
        If m Is Nothing Then Return Double.NaN
        If m.ALR_D > 0 Then Return m.ALR_D
        If m.ALR_G > 0 Then Return m.ALR_G
        Return Double.NaN
    End Function

    ''' <summary>Un punto por muro con ALR y cortante calculados; los demás se omiten.</summary>
    Public Function PuntosMapa(muros As IEnumerable(Of Muro)) As List(Of PuntoMapa)
        Dim res As New List(Of PuntoMapa)
        If muros Is Nothing Then Return res
        For Each m In muros
            Dim b = SeccionBase(m)
            If b Is Nothing Then Continue For
            Dim alr = ALRMapa(m)
            Dim v = CortanteNormalizado(b.Vu, b.Lw_Planos, b.tw_Planos, b.fc)
            If Double.IsNaN(alr) OrElse Double.IsNaN(v) Then Continue For
            Dim h = AlturaMuro(m)
            Dim r = If(Double.IsNaN(h) OrElse b.Lw_Planos <= 0, Double.NaN, h / b.Lw_Planos)
            res.Add(New PuntoMapa With {
                .Label = If(String.IsNullOrEmpty(m.Label), m.Name, m.Label),
                .Direccion = m.Direccion,
                .ALR = alr, .VNorm = v, .HwLw = r,
                .Esbeltez = If(Double.IsNaN(r), eEsbeltez.Esbelto, ClasificarEsbeltez(r)),
                .Protagonico = (m.TipoMuro = eTipoMuro.Protagonico)
            })
        Next
        Return res
    End Function

    ''' <summary>Ficha del edificio: indicadores globales por dirección.</summary>
    Public Function CalcularFicha(muros As cMuros) As FichaEdificio
        Dim f As New FichaEdificio
        If muros Is Nothing OrElse muros.Lista_Muros Is Nothing Then Return f
        Dim lista = muros.Lista_Muros.Where(Function(m) m IsNot Nothing).ToList()

        f.NPisos = MurosMacroService.NumeroPisos(lista)
        Dim alturas = lista.Select(Function(m) AlturaMuro(m)).Where(Function(h) Not Double.IsNaN(h)).ToList()
        If alturas.Count > 0 Then f.AlturaMax = alturas.Max()
        Dim fcs = lista.Select(Function(m) SeccionBase(m)).Where(Function(s) s IsNot Nothing AndAlso s.fc > 0).Select(Function(s) CDbl(s.fc)).ToList()
        If fcs.Count > 0 Then f.FcMin = fcs.Min() : f.FcMax = fcs.Max()

        Dim mapa = PuntosMapa(lista)
        LlenarDireccion(f.X, lista.Where(Function(m) m.Direccion = eDireccion.X).ToList(),
                        mapa.Where(Function(p) p.Direccion = eDireccion.X).ToList(), muros.Densidad_X, muros.IM_X)
        LlenarDireccion(f.Y, lista.Where(Function(m) m.Direccion = eDireccion.Y).ToList(),
                        mapa.Where(Function(p) p.Direccion = eDireccion.Y).ToList(), muros.Densidad_Y, muros.IM_Y)
        Return f
    End Function

    Private Sub LlenarDireccion(d As IndicadoresDireccion, ms As List(Of Muro), pts As List(Of PuntoMapa),
                                densidad As Single, im As Single)
        d.NMuros = ms.Count
        d.NProtagonicos = ms.Where(Function(m) m.TipoMuro = eTipoMuro.Protagonico).Count()
        d.Densidad = densidad
        d.IM = im
        d.PctVProtagonicos = ms.Where(Function(m) m.TipoMuro = eTipoMuro.Protagonico).Sum(Function(m) CDbl(m.Porc_Vs))
        Dim alrs = ms.Select(Function(m) ALRMapa(m)).Where(Function(a) Not Double.IsNaN(a)).ToList()
        If alrs.Count > 0 Then d.ALRMax = alrs.Max() : d.ALRProm = alrs.Average()
        If pts.Count > 0 Then d.VNormMax = pts.Max(Function(p) p.VNorm)
        For Each m In ms
            Dim fila = MurosResumenService.CalcularFila(m)
            If fila.EBIzq <> "No Requiere" OrElse fila.EBDer <> "No Requiere" Then d.NConEB += 1
            If fila.Cumple Then d.NCumplen += 1
        Next
    End Sub

End Module
