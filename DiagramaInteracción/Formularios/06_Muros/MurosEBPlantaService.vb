''' <summary>
''' Elementos de borde de una sección leídos para dibujarlos en planta: qué extremo (I/D) los
''' requiere, si es especial, largo requerido vs. colocado y Ash colocado/requerido, y en qué
''' lado del rectángulo de la planta cae cada extremo. Sin UI: ARCO.Tests/MurosEBPlantaServiceTests.
''' </summary>
Public NotInheritable Class MurosEBPlantaService
    Private Sub New()
    End Sub

    Public Enum eEstadoEB
        NoRequiere
        SinRefuerzo     ' requiere y no hay EB colocado (L = 0 o sin Ash requerido calculado)
        Corto           ' el colocado es más corto que el requerido
        AshInsuficiente ' Ash colocado/requerido < UMBRAL_CD
        Cumple
    End Enum

    Public Structure ExtremoEB
        Public Requiere As Boolean
        Public Especial As Boolean      ' especial (C.21.9.6.2/3); si no, no especial (C.21.9.6.5)
        Public LReq As Double           ' m (largo horizontal requerido, máx Top/Bot)
        Public LCol As Double           ' m (largo colocado)
        Public AshRel As Double         ' colocado/requerido de los extremos que requieren; NaN sin dato
        Public Estado As eEstadoEB
    End Structure

    ''' <summary>Extremo I (izquierdo) o D (derecho) de la sección, combinando Top y Bot: requiere si alguno requiere.</summary>
    Public Shared Function Extremo(sec As SeccionMuro, esI As Boolean) As ExtremoEB
        Dim r As New ExtremoEB With {.AshRel = Double.NaN, .Estado = eEstadoEB.NoRequiere}
        If sec Is Nothing Then Return r
        Dim top = If(esI, sec.EB_I_Top, sec.EB_D_Top), bot = If(esI, sec.EB_I_Bot, sec.EB_D_Bot)
        Dim reqTopE = If(esI, sec.Req_EB_I_Top_Esp, sec.Req_EB_D_Top_Esp), reqTopN = If(esI, sec.Req_EB_I_Top_NoEsp, sec.Req_EB_D_Top_NoEsp)
        Dim reqBotE = If(esI, sec.Req_EB_I_Bot_Esp, sec.Req_EB_D_Bot_Esp), reqBotN = If(esI, sec.Req_EB_I_Bot_NoEsp, sec.Req_EB_D_Bot_NoEsp)
        Dim reqTop = reqTopE OrElse reqTopN, reqBot = reqBotE OrElse reqBotN
        r.Requiere = reqTop OrElse reqBot
        If Not r.Requiere Then Return r
        r.Especial = reqTopE OrElse reqBotE
        For Each par In {(reqTop, top), (reqBot, bot)}
            If Not par.Item1 OrElse par.Item2 Is Nothing Then Continue For
            r.LReq = Math.Max(r.LReq, par.Item2.L_EB_Req)
            r.LCol = Math.Max(r.LCol, par.Item2.L_EB)
            If par.Item2.RefH IsNot Nothing AndAlso par.Item2.RefH_Req > 0 Then
                Dim rel = CDbl(par.Item2.RefH.Acero_T) / par.Item2.RefH_Req
                If Double.IsNaN(r.AshRel) OrElse rel < r.AshRel Then r.AshRel = rel
            End If
        Next
        If r.LCol <= 0 OrElse Double.IsNaN(r.AshRel) Then
            r.Estado = eEstadoEB.SinRefuerzo
        ElseIf Math.Round(r.LCol, 3) < Math.Round(r.LReq, 3) Then
            r.Estado = eEstadoEB.Corto
        ElseIf Math.Round(r.AshRel, 2) < Funciones_00_Varias.UMBRAL_CD Then
            r.Estado = eEstadoEB.AshInsuficiente
        Else
            r.Estado = eEstadoEB.Cumple
        End If
        Return r
    End Function

    ''' <summary>
    ''' True si el extremo I cae en la coordenada global MENOR del muro (izquierda en X, abajo en Y).
    ''' I es el extremo negativo del eje local a lo largo del muro (AxisAngle de ETABS; ARCO toma
    ''' M3 &gt; 0 = compresión en D). Sin ángulo (proyecto viejo) se supone 0° / 90°: I en la menor.
    ''' </summary>
    Public Shared Function IEnCoordenadaMenor(m As Muro) As Boolean
        If m Is Nothing OrElse Double.IsNaN(m.AxisAngle) Then Return True
        Dim a = m.AxisAngle * Math.PI / 180
        Dim c = Math.Round(Math.Cos(a), 9), s = Math.Round(Math.Sin(a), 9)
        Return If(m.Direccion = eNumeradores.eDireccion.X, c >= 0, s >= 0)
    End Function

    ''' <summary>
    ''' C/D de un extremo: mín(Ash colocado/requerido, L colocado/L requerido) con lo que haya.
    ''' NaN si no requiere o no hay ninguno de los dos datos. Un EB requerido sin colocar con
    ''' L requerido calculado da 0 (no cumple), no "sin dato".
    ''' </summary>
    Public Shared Function Indice(e As ExtremoEB) As Double
        If Not e.Requiere Then Return Double.NaN
        Dim v = e.AshRel
        If e.LReq > 0 Then
            Dim rl = e.LCol / e.LReq
            If Double.IsNaN(v) OrElse rl < v Then v = rl
        End If
        Return v
    End Function

    ''' <summary>Peor extremo (I/D) de la sección. NaN si ninguno requiere o no hay dato.</summary>
    Public Shared Function IndiceSeccion(sec As SeccionMuro) As Double
        Dim a = Indice(Extremo(sec, True)), b = Indice(Extremo(sec, False))
        If Double.IsNaN(a) Then Return b
        If Double.IsNaN(b) Then Return a
        Return Math.Min(a, b)
    End Function

    Public Shared Function TextoEstado(e As ExtremoEB) As String
        Select Case e.Estado
            Case eEstadoEB.NoRequiere : Return "no requiere"
            Case eEstadoEB.SinRefuerzo : Return "requiere, sin EB colocado"
            Case eEstadoEB.Corto : Return $"corto: colocado {e.LCol:0.00} m < requerido {e.LReq:0.00} m"
            Case eEstadoEB.AshInsuficiente : Return $"Ash col/req = {e.AshRel:0.00} (no cumple)"
            Case Else : Return $"cumple (Ash col/req = {e.AshRel:0.00})"
        End Select
    End Function
End Class
