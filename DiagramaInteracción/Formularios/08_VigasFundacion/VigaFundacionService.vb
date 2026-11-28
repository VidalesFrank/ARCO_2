Imports ARCO.Funciones_00_Varias

''' <summary>
''' Cálculo de una viga de fundación (amarre): diagrama de interacción
''' (compresión/tracción 0.25·Aa·P de la columna) y requisitos normativos
''' (dimensión ≥ L/20, ρ ≥ 0.33 %, separación de estribos). Sacado de
''' Form_08_VigasFundacion (2026-11-28) sin cambios de lógica; el umbral de
''' cumplimiento ahora es UMBRAL_CD (0.90, el mismo valor que estaba fijo).
''' </summary>
Public Class VigaFundacionService

    Public Shared Sub CalcularViga(vf As cVigaFundacion,
                              ByRef phiMnOut As List(Of Single),
                              ByRef phiPnOut As List(Of Single))
        Dim B   As Single = CSng(vf.B)
        Dim H   As Single = CSng(vf.H)
        Dim rec As Double = vf.Recubrimiento
        Dim fc  As Single = CSng(vf.fc)
        Dim fy  As Single = CSng(vf.fy)

        ' ── Armar lista de refuerzo ───────────────────────────────────────────
        Dim lista As New List(Of RefuerzoSimple)()
        Dim id As Integer = 0

        Dim dbSup  As Single = CSng(DiametroRefuerzo(vf.BarraSup))
        Dim asbSup As Single = CSng(AreaRefuerzo(vf.BarraSup))
        Dim ySup   As Single = CSng(H / 2.0 - rec)
        Dim bEfSup As Single = CSng(vf.B - 2.0 * rec)
        Dim sepSup As Single = If(vf.CantSup > 1, bEfSup / (vf.CantSup - 1), 0)
        For i = 0 To vf.CantSup - 1
            Dim xb = If(vf.CantSup > 1, CSng(-vf.B / 2.0 + rec + i * sepSup), 0.0F)
            lista.Add(New RefuerzoSimple(id, vf.BarraSup, dbSup, asbSup, xb, ySup))
            id += 1
        Next

        Dim dbInf  As Single = CSng(DiametroRefuerzo(vf.BarraInf))
        Dim asbInf As Single = CSng(AreaRefuerzo(vf.BarraInf))
        Dim yInf   As Single = CSng(-(H / 2.0 - rec))
        Dim bEfInf As Single = CSng(vf.B - 2.0 * rec)
        Dim sepInf As Single = If(vf.CantInf > 1, bEfInf / (vf.CantInf - 1), 0)
        For i = 0 To vf.CantInf - 1
            Dim xb = If(vf.CantInf > 1, CSng(-vf.B / 2.0 + rec + i * sepInf), 0.0F)
            lista.Add(New RefuerzoSimple(id, vf.BarraInf, dbInf, asbInf, xb, yInf))
            id += 1
        Next

        ' ── Diagrama de interacción ───────────────────────────────────────────
        Dim result   = Funcion_Diagrama_Interaccion(B, H, lista, fc, fy, 200000, 0)
        phiMnOut = result.Item1
        phiPnOut = result.Item2

        vf.PhiPn_Max = phiPnOut.Max()
        vf.PhiPn_Min = phiPnOut.Min()

        ' Pu diseño = 0.25 × Aa × P_Columna (ya calculado en LeerFormEnViga)
        Dim pu As Double = vf.Pu
        If pu > 0.1 Then
            vf.CD_Comp = vf.PhiPn_Max / pu
            vf.CD_Trac = Math.Abs(vf.PhiPn_Min) / pu
        Else
            vf.CD_Comp = 9.99
            vf.CD_Trac = 9.99
        End If

        ' ── Áreas de acero ────────────────────────────────────────────────────
        vf.As_Prov_Sup = vf.CantSup * AreaRefuerzo(vf.BarraSup) / 100.0
        vf.As_Prov_Inf = vf.CantInf * AreaRefuerzo(vf.BarraInf) / 100.0

        ' ── Requisito 1: dimensiones (max(B,H) ≥ L/20) ───────────────────────
        Dim dimMax = Math.Max(vf.B, vf.H)
        Dim hMin   = vf.L / 20.0
        vf.CumpleDim  = (dimMax >= hMin)
        vf.DetalleDim = $"max(B,H) = {dimMax * 100:F0} cm,  L/20 = {hMin * 100:F0} cm"

        ' ── Requisito 2: cuantía mín. ρ ≥ 0.33% ──────────────────────────────
        Dim agEfect  = vf.B * (vf.H - vf.Recubrimiento)
        Dim rhoSup   = (vf.As_Prov_Sup / 10000.0) / agEfect
        Dim rhoInf   = (vf.As_Prov_Inf / 10000.0) / agEfect
        Dim rhoMin   = Math.Min(rhoSup, rhoInf)
        vf.CumpleCuantia  = (rhoMin >= 0.0033)
        vf.DetalleCuantia = $"ρ_mín = {rhoMin * 100:F3}%  (mín = 0.33%)"

        ' ── Requisito 3: separación estribos ──────────────────────────────────
        Dim sepMax = Math.Min(Math.Min(vf.B, vf.H) / 2.0, 0.3)
        vf.CumpleEstribo  = (vf.SepEstribo <= sepMax)
        vf.DetalleEstribo = $"s = {vf.SepEstribo * 100:F0} cm,  s_máx = {sepMax * 100:F0} cm"

        ' ── Estado general ────────────────────────────────────────────────────
        vf.CumpleDI        = (vf.CD_Comp >= Funciones_00_Varias.UMBRAL_CD) AndAlso (vf.CD_Trac >= Funciones_00_Varias.UMBRAL_CD)
        vf.CumpleNormativo = vf.CumpleDim AndAlso vf.CumpleCuantia AndAlso vf.CumpleEstribo
        vf.Cumple    = vf.CumpleDI AndAlso vf.CumpleNormativo
        vf.Calculado = True
    End Sub

End Class
