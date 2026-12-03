' ═══════════════════════════════════════════════════════════════════════════════
'  NervioReporteService — lógica (sin UI) del Reporte de Revisión de Nervios
'
'  Una sola definición de qué tramo entra al reporte, qué C/D se lee en cada
'  zona y cuándo un tramo o un nervio cumple. La usan las tres pestañas
'  (Flexión, Cortante, Resumen Completo) y sus hojas de Excel, para que la
'  grilla y el archivo no puedan decir cosas distintas.
'
'  Convenciones de C/D por zona (ZonaCD):
'    · NaN  = no aplica / sin dato (Mu o Vu ≈ 0, que el cálculo marca con 99.0,
'             o cortante sin calcular). Se muestra "—" y NO cuenta para el veredicto.
'    · 0.00 = hay demanda y no hay refuerzo en la zona (φMn = 0). NO cumple.
'             Antes se mostraba "—" y el tramo pasaba como si cumpliera.
'  Umbral: Funciones_00_Varias.UMBRAL_CD (único del programa).
' ═══════════════════════════════════════════════════════════════════════════════
Public Class NervioReporteService

    Private Const SENTINELA_NO_APLICA As Double = 99.0

    Public Enum EstadoRevision
        OK = 0
        Revisar = 1
        Pendiente = 2
        SinDatos = 3
    End Enum

    ''' <summary>Una fila por nervio en la pestaña "Resumen Completo".</summary>
    Public Class FilaResumenNervio
        Public Property Nervio As cNervio
        Public Property Piso As String
        Public Property Nombre As String
        Public Property FramesEtabs As String
        Public Property TramosTotales As Integer
        Public Property TramosCalculados As Integer
        ''' <summary>Mínimos C/D del nervio (NaN = no aplica en ningún tramo).</summary>
        Public Property CDNegMin As Double = Double.NaN
        Public Property CDPosMin As Double = Double.NaN
        Public Property CDCortanteMin As Double = Double.NaN
        Public Property EstadoFlexion As EstadoRevision
        Public Property EstadoCortante As EstadoRevision
        Public Property Estado As EstadoRevision
        ''' <summary>Chequeo con el menor C/D: "A-B · apoyo I M(-)". Vacío si no hay ninguno.</summary>
        Public Property Gobierna As String = ""
        Public Property CDGobernante As Double = Double.NaN
        Public ReadOnly Property TramosTexto As String
            Get
                Return $"{TramosCalculados}/{TramosTotales}"
            End Get
        End Property
    End Class

    ' =========================================================================
    ' Inclusión
    ' =========================================================================

    ''' <summary>El tramo entra al reporte si tiene alguna capacidad a flexión (refuerzo calculado).</summary>
    Public Shared Function TramoCalculado(fn As cFrameNervio) As Boolean
        If fn Is Nothing Then Return False
        Return fn.PhiMn_Sup_I > 0 OrElse fn.PhiMn_Inf_C > 0 OrElse fn.PhiMn_Sup_D > 0
    End Function

    Public Shared Function CortanteCalculado(fn As cFrameNervio) As Boolean
        If fn Is Nothing Then Return False
        Return fn.PhiVn_I > 0 OrElse fn.PhiVn_D > 0
    End Function

    ' =========================================================================
    ' C/D por zona
    ' =========================================================================

    ''' <summary>
    ''' C/D legible de una zona: NaN si no aplica (sentinela 99, NaN, ∞, negativo);
    ''' si no, el valor tal cual (0 = demanda sin refuerzo).
    ''' </summary>
    Public Shared Function ZonaCD(cd As Double) As Double
        If Double.IsNaN(cd) OrElse Double.IsInfinity(cd) Then Return Double.NaN
        If cd < 0 OrElse cd >= SENTINELA_NO_APLICA Then Return Double.NaN
        Return cd
    End Function

    Public Shared Function CDNegI(fn As cFrameNervio) As Double
        Return ZonaCD(fn.CD_M_Sup_I)
    End Function

    Public Shared Function CDPosC(fn As cFrameNervio) As Double
        Return ZonaCD(fn.CD_M_Inf_C)
    End Function

    Public Shared Function CDNegD(fn As cFrameNervio) As Double
        Return ZonaCD(fn.CD_M_Sup_D)
    End Function

    ''' <summary>C/D a cortante izq.; NaN si φVn no se calculó o Vu ≈ 0.</summary>
    Public Shared Function CDCorI(fn As cFrameNervio) As Double
        If fn.PhiVn_I <= 0 Then Return Double.NaN
        Return ZonaCD(fn.CD_Cortante_I)
    End Function

    Public Shared Function CDCorD(fn As cFrameNervio) As Double
        If fn.PhiVn_D <= 0 Then Return Double.NaN
        Return ZonaCD(fn.CD_Cortante_D)
    End Function

    ''' <summary>True si el C/D tiene dato y está por debajo del umbral único.</summary>
    Public Shared Function NoCumple(cd As Double) As Boolean
        Return Not Double.IsNaN(cd) AndAlso cd < Funciones_00_Varias.UMBRAL_CD
    End Function

    ' =========================================================================
    ' Por tramo
    ' =========================================================================

    ''' <summary>Zonas de flexión que no cumplen, en texto para "Observaciones" ("" si ninguna).</summary>
    Public Shared Function ObservacionFlexion(fn As cFrameNervio) As String
        Dim obs As New List(Of String)
        AgregarObs(obs, CDNegI(fn), fn.PhiMn_Sup_I, "apoyo I por M(-)")
        AgregarObs(obs, CDPosC(fn), fn.PhiMn_Inf_C, "centro por M(+)")
        AgregarObs(obs, CDNegD(fn), fn.PhiMn_Sup_D, "apoyo D por M(-)")
        Return If(obs.Count > 0, "En " & String.Join(" y ", obs), "")
    End Function

    Private Shared Sub AgregarObs(obs As List(Of String), cd As Double, phiMn As Double, texto As String)
        If Not NoCumple(cd) Then Return
        obs.Add(If(phiMn > 0, texto, texto & " (sin refuerzo)"))
    End Sub

    Public Shared Function CumpleFlexionTramo(fn As cFrameNervio) As Boolean
        Return Not (NoCumple(CDNegI(fn)) OrElse NoCumple(CDPosC(fn)) OrElse NoCumple(CDNegD(fn)))
    End Function

    Public Shared Function CumpleCortanteTramo(fn As cFrameNervio) As Boolean
        Return Not (NoCumple(CDCorI(fn)) OrElse NoCumple(CDCorD(fn)))
    End Function

    ''' <summary>Etiqueta del tramo: ejes de apoyo "A-B" o, si no hay, el label ETABS.</summary>
    Public Shared Function TramoLabel(fn As cFrameNervio) As String
        If Not String.IsNullOrWhiteSpace(fn.EjeApoyo_I) OrElse
           Not String.IsNullOrWhiteSpace(fn.EjeApoyo_D) Then
            Return $"{fn.EjeApoyo_I}-{fn.EjeApoyo_D}"
        End If
        Return fn.ObjectLabel
    End Function

    Public Shared Function NombreNervio(n As cNervio) As String
        Return If(String.IsNullOrWhiteSpace(n.NombrePlano), n.Nombre, n.NombrePlano)
    End Function

    ' =========================================================================
    ' Resumen completo (una fila por nervio)
    ' =========================================================================

    ''' <summary>
    ''' Resumen de un nervio. Nothing si ningún tramo está calculado (no se revisó).
    ''' Estado: Revisar si algún chequeo no cumple (tiene prioridad: es un hallazgo
    ''' concreto); Pendiente si no falla nada pero hay tramos sin calcular o sin
    ''' cortante; OK en otro caso.
    ''' </summary>
    Public Shared Function ResumenNervio(n As cNervio) As FilaResumenNervio
        If n Is Nothing OrElse n.Frames Is Nothing Then Return Nothing
        Dim calculados = n.Frames.Where(AddressOf TramoCalculado).ToList()
        If calculados.Count = 0 Then Return Nothing

        Dim fila As New FilaResumenNervio With {
            .Nervio = n,
            .Piso = n.Piso,
            .Nombre = NombreNervio(n),
            .FramesEtabs = String.Join(", ", n.Frames.Select(Function(f) f.ObjectLabel)),
            .TramosTotales = n.Frames.Count,
            .TramosCalculados = calculados.Count
        }

        Dim hayCortante As Boolean = False
        Dim falla As Boolean = False
        Dim faltaCortante As Boolean = False

        For Each fn In calculados
            Dim tramo = TramoLabel(fn)
            Considerar(fila, CDNegI(fn), tramo, "apoyo I M(-)", "neg")
            Considerar(fila, CDPosC(fn), tramo, "centro M(+)", "pos")
            Considerar(fila, CDNegD(fn), tramo, "apoyo D M(-)", "neg")

            If CortanteCalculado(fn) Then
                hayCortante = True
                Considerar(fila, CDCorI(fn), tramo, "cortante I", "cor")
                Considerar(fila, CDCorD(fn), tramo, "cortante D", "cor")
            Else
                faltaCortante = True
            End If
        Next

        Dim fallaFlex = calculados.Any(Function(f) Not CumpleFlexionTramo(f))
        Dim fallaCor = calculados.Any(Function(f) CortanteCalculado(f) AndAlso Not CumpleCortanteTramo(f))

        fila.EstadoFlexion = If(fallaFlex, EstadoRevision.Revisar, EstadoRevision.OK)
        If Not hayCortante Then
            fila.EstadoCortante = EstadoRevision.SinDatos
        ElseIf fallaCor Then
            fila.EstadoCortante = EstadoRevision.Revisar
        Else
            fila.EstadoCortante = EstadoRevision.OK
        End If

        falla = fallaFlex OrElse fallaCor
        Dim pendiente = fila.TramosCalculados < fila.TramosTotales OrElse faltaCortante
        If falla Then
            fila.Estado = EstadoRevision.Revisar
        ElseIf pendiente Then
            fila.Estado = EstadoRevision.Pendiente
        Else
            fila.Estado = EstadoRevision.OK
        End If

        Return fila
    End Function

    Private Shared Sub Considerar(fila As FilaResumenNervio, cd As Double, tramo As String,
                                  chequeo As String, grupo As String)
        If Double.IsNaN(cd) Then Return
        Select Case grupo
            Case "neg" : fila.CDNegMin = MinNaN(fila.CDNegMin, cd)
            Case "pos" : fila.CDPosMin = MinNaN(fila.CDPosMin, cd)
            Case "cor" : fila.CDCortanteMin = MinNaN(fila.CDCortanteMin, cd)
        End Select
        If Double.IsNaN(fila.CDGobernante) OrElse cd < fila.CDGobernante Then
            fila.CDGobernante = cd
            fila.Gobierna = $"{tramo} · {chequeo}"
        End If
    End Sub

    Private Shared Function MinNaN(actual As Double, nuevo As Double) As Double
        If Double.IsNaN(actual) Then Return nuevo
        Return Math.Min(actual, nuevo)
    End Function

    ''' <summary>Filas del resumen completo, en el orden de los nervios; omite los no calculados.</summary>
    Public Shared Function ResumenCompleto(nervios As cNervios) As List(Of FilaResumenNervio)
        Dim lista As New List(Of FilaResumenNervio)
        If nervios Is Nothing OrElse nervios.Elementos Is Nothing Then Return lista
        For Each n In nervios.Elementos
            Dim fila = ResumenNervio(n)
            If fila IsNot Nothing Then lista.Add(fila)
        Next
        Return lista
    End Function

    Public Shared Function TextoEstado(e As EstadoRevision) As String
        Select Case e
            Case EstadoRevision.OK : Return "OK"
            Case EstadoRevision.Revisar : Return "Revisar"
            Case EstadoRevision.Pendiente : Return "Pendiente"
            Case Else : Return "Sin datos"
        End Select
    End Function

End Class
