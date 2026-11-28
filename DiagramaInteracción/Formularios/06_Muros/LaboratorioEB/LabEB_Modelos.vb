' ════════════════════════════════════════════════════════════════════════════
'  LABORATORIO DE ELEMENTOS DE BORDE — MODO EXPERIMENTAL (2026-11-28)
'
'  Herramienta de estudio: NO alimenta el diseño de muros ni escribe en el
'  proyecto. Los métodos se clasifican como Normativo / Comparativo /
'  Investigación y la clase viaja con cada resultado para que la interfaz y
'  los reportes nunca los mezclen.
'
'  Unidades: m, kN, rad, 1/m. Compresión positiva en deformaciones y en P.
'  Ver docs/laboratorio-eb.md (fundamentación y ejemplo manual).
' ════════════════════════════════════════════════════════════════════════════
Namespace LaboratorioEB

    Public Enum ClaseMetodo
        Normativo
        Comparativo
        Investigacion
    End Enum

    ''' <summary>Qué C se usa en el índice. Nominal ≠ Demanda: no son intercambiables.</summary>
    Public Enum TipoC
        NoDisponible
        Nominal        ' Pu mayorada + resistencia nominal (Whitney, εcu = 0.003)
        Demanda        ' equilibrio de fibras bajo la curvatura demandada
    End Enum

    Public Enum EstadoEval
        NoEvaluable    ' gris: falta información o el método no aplica
        Cumple         ' verde
        Alerta         ' ámbar: índice ≥ umbral de alerta
        Excede         ' rojo: índice ≥ 1.00
    End Enum

    ''' <summary>Tratamiento de la curvatura en la base (las diferencias centrales no aplican ahí).</summary>
    Public Enum TratamientoBase
        Empotrado      ' θ(0) = 0 → φ0 = 2(u1 − u0)/h1²
        Extrapolado    ' lineal desde las curvaturas de los niveles 1 y 2
        NoEvaluable
    End Enum

    ''' <summary>Un nivel del muro (nivel 0 = base). Lo que no se conoce queda en NaN.</summary>
    Public Class NivelLab
        Public Nombre As String = ""
        Public Z As Double                       ' m, desde la base del muro
        Public U As Double = Double.NaN          ' desplazamiento horizontal en el plano del muro [m]
        Public Lw As Double = Double.NaN         ' longitud de la sección [m]
        Public Cnom As Double = Double.NaN       ' m
        Public Cdemanda As Double = Double.NaN   ' m (si se conoce de otra fuente)
        Public Theta As Double = Double.NaN      ' rotación seccional dada [rad]
        ''' <summary>Desplazamientos verticales de los nodos de la sección (X local desde el centro, V hacia arriba).</summary>
        Public NodosV As New List(Of (X As Double, V As Double))
    End Class

    Public Class MuroLab
        Public Nombre As String = ""
        Public Niveles As New List(Of NivelLab)

        Public ReadOnly Property H As Double
            Get
                If Niveles.Count < 2 Then Return 0
                Return Niveles(Niveles.Count - 1).Z - Niveles(0).Z
            End Get
        End Property

        ''' <summary>Comprueba orden, alturas y datos mínimos. Devuelve los problemas encontrados.</summary>
        Public Function Validar() As List(Of String)
            Dim errores As New List(Of String)
            If Niveles.Count < 2 Then errores.Add("Se necesitan al menos dos niveles (base y cubierta).") : Return errores
            For i = 1 To Niveles.Count - 1
                If Not (Niveles(i).Z > Niveles(i - 1).Z) Then
                    errores.Add($"Los niveles no crecen en altura entre '{Niveles(i - 1).Nombre}' y '{Niveles(i).Nombre}'.")
                End If
            Next
            If Niveles.Any(Function(n) Double.IsNaN(n.Lw) OrElse n.Lw <= 0) Then errores.Add("Hay niveles sin longitud de muro lw.")
            Return errores
        End Function

        Public Function TieneDesplazamientos() As Boolean
            Return Niveles.Count >= 2 AndAlso Niveles.All(Function(n) Not Double.IsNaN(n.U))
        End Function
    End Class

    Public Class ParametrosLabEB
        Public DeltaObjetivo As Double = Double.NaN   ' m; NaN → U de la cubierta
        Public DerivaMinima As Double = 0.007         ' NSR-10 C.21.9.6.2 (DES); la empresa usa 0.0035 en DMO
        Public EpsLim As Double = 0.003               ' referencia editable, no criterio universal de falla
        Public Lp As Double = Double.NaN              ' m; NaN → FactorLpLw·lw(base)
        Public FactorLpLw As Double = 0.5
        Public FraccionPlastica As Double = 0.65
        Public UmbralAlerta As Double = 0.9           ' ámbar desde aquí; rojo desde 1.00
        Public Base As TratamientoBase = TratamientoBase.Empotrado
        Public CurvaturaCero As Double = 0.0000001    ' 1/m: por debajo, Clim = ∞ (no gobierna)
        Public TolReconstruccion As Double = 0.0001   ' relativa, desplazamiento de cubierta
        Public R2Minimo As Double = 0.95              ' calidad mínima del ajuste plano (método E)
        Public SegmentosIntegracion As Integer = 2000

        Public Function Copia() As ParametrosLabEB
            Return DirectCast(MemberwiseClone(), ParametrosLabEB)
        End Function
    End Class

    Public Class ResultadoNivelLab
        Public Nivel As String = ""
        Public Z As Double
        Public NombreMagnitud As String = ""      ' "δu/H", "r", "γ", "φ", ...
        Public Magnitud As Double = Double.NaN
        Public Clim As Double = Double.NaN        ' +∞ = no gobierna; NaN = no evaluable
        Public C As Double = Double.NaN
        Public TipoC As TipoC = TipoC.NoDisponible
        Public Indice As Double = Double.NaN      ' C / Clim
        Public Estado As EstadoEval = EstadoEval.NoEvaluable
        Public EsSeccionCritica As Boolean
        Public Ecuacion As String = ""
        Public Advertencias As New List(Of String)
        Public Intermedios As New Dictionary(Of String, Double)
    End Class

    Public Class ResultadoMetodoLab
        Public Id As String = ""
        Public Nombre As String = ""
        Public Clase As ClaseMetodo
        Public Referencia As String = ""
        Public Hipotesis As New List(Of String)
        Public Advertencias As New List(Of String)
        Public Parametros As New Dictionary(Of String, Double)
        Public Niveles As New List(Of ResultadoNivelLab)

        Public Function IndiceMaximo() As Double
            Dim v = Niveles.Where(Function(n) Not Double.IsNaN(n.Indice)).Select(Function(n) n.Indice).ToList()
            Return If(v.Count = 0, Double.NaN, v.Max())
        End Function
    End Class

    Public Interface IMetodoEB
        ReadOnly Property Id As String
        ReadOnly Property Nombre As String
        ReadOnly Property Clase As ClaseMetodo
        Function Evaluar(muro As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
    End Interface

    ''' <summary>Reglas comunes: índice, estado y Clim por relación de deformación.</summary>
    Public NotInheritable Class ReglasLab
        Private Sub New()
        End Sub

        ''' <summary>Clim = lw / [600·max(|r|, rmin)] (forma de NSR-10 C.21.9.6.2).</summary>
        Public Shared Function ClimPorRelacion(lw As Double, r As Double, rMin As Double) As Double
            If Double.IsNaN(lw) OrElse Double.IsNaN(r) Then Return Double.NaN
            Return lw / (600.0 * Math.Max(Math.Abs(r), rMin))
        End Function

        ''' <summary>Clim,φ = εlim / |φ|; +∞ si la curvatura es prácticamente nula.</summary>
        Public Shared Function ClimPorCurvatura(epsLim As Double, phi As Double, phiCero As Double) As Double
            If Double.IsNaN(phi) Then Return Double.NaN
            If Math.Abs(phi) < phiCero Then Return Double.PositiveInfinity
            Return epsLim / Math.Abs(phi)
        End Function

        ''' <summary>Llena Indice y Estado de un nivel a partir de C y Clim.</summary>
        Public Shared Sub Calificar(n As ResultadoNivelLab, umbralAlerta As Double)
            If Double.IsNaN(n.C) OrElse Double.IsNaN(n.Clim) OrElse n.TipoC = TipoC.NoDisponible Then
                n.Indice = Double.NaN : n.Estado = EstadoEval.NoEvaluable : Return
            End If
            n.Indice = If(Double.IsPositiveInfinity(n.Clim), 0.0, n.C / n.Clim)
            If n.Indice >= 1.0 Then
                n.Estado = EstadoEval.Excede
            ElseIf n.Indice >= umbralAlerta Then
                n.Estado = EstadoEval.Alerta
            Else
                n.Estado = EstadoEval.Cumple
            End If
        End Sub
    End Class

End Namespace
