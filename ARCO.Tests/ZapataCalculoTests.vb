Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Traslado del cálculo de Form_07_Pag_Zapatas.Button1_Click a ZapataService
''' (2026-11-28). La prueba central cruza ResumenCalculoZapata.Acumular contra
''' una COPIA LITERAL del código original del formulario (tomada de git, commit
''' 728ce9e) sobre miles de combinaciones aleatorias.
''' </summary>
<TestClass>
Public Class ZapataCalculoTests

    ' ── Copia literal del resumen original (dos bucles, EST y DIN) ─────────
    Private Class RefResumen
        Public g_Esf_max As Double = Double.MinValue, g_adm As Double, F_Esf As Double = Double.MaxValue
        Public g_Esf_max_Din As Double = Double.MinValue, g_adm_Din As Double, F_Esf_Din As Double = Double.MaxValue
        Public Vu_Punzonamiento_max As Double = Double.MinValue, Vc_Punzonamiento As Double = Double.MaxValue
        Public check_Punzonamiento As Boolean, F_Punzonamiento As Double = Double.MaxValue
        Public Vu_Cortante_max As Double = Double.MinValue, Vc_Cortante As Double, Check_Cortante As Boolean
        Public F_Cortante As Double = Double.MaxValue
        Public M_Max As Double = Double.MinValue, Rho_Req As Double, Rho_Col As Double, F_Momento As Double = Double.MaxValue
    End Class

    Private Shared Function Referencia(Elemento As cZapata, est As List(Of ResultadoZapata), din As List(Of ResultadoZapata)) As RefResumen
        Dim o As New RefResumen
        With o
            For Each res In est
                .g_Esf_max = Math.Max(.g_Esf_max, res.qMax)
                If (Elemento.qAdm_Est / .g_Esf_max) < .F_Esf Then
                    .g_adm = Elemento.qAdm_Est
                    .F_Esf = Elemento.qAdm_Est / .g_Esf_max
                End If
                Dim vuAbs As Double = Math.Abs(res.Vu_p)
                If vuAbs > 0 AndAlso (res.Vc_p / vuAbs) < .F_Punzonamiento Then
                    .Vu_Punzonamiento_max = Math.Max(.Vu_Punzonamiento_max, vuAbs)
                    .Vc_Punzonamiento = Math.Min(.Vc_Punzonamiento, res.Vc_p)
                    .check_Punzonamiento = res.CumplePunzonamiento
                    .F_Punzonamiento = res.Vc_p / vuAbs
                End If
                Dim Vu_C_max As Double = Math.Max(res.Vu1_C, res.Vu3_C)
                If Vu_C_max > 0 AndAlso (res.Vc2_C / Vu_C_max) < .F_Cortante Then
                    .Vu_Cortante_max = Vu_C_max
                    .Vc_Cortante = res.Vc2_C
                    .Check_Cortante = res.CumpleCortante_1 And res.CumpleCortante_3
                    .F_Cortante = res.Vc2_C / Vu_C_max
                End If
                Vu_C_max = Math.Max(res.Vu2_C, res.Vu4_C)
                If Vu_C_max > 0 AndAlso (res.Vc1_C / Vu_C_max) < .F_Cortante Then
                    .Vu_Cortante_max = Vu_C_max
                    .Vc_Cortante = res.Vc1_C
                    .Check_Cortante = res.CumpleCortante_2 And res.CumpleCortante_4
                    .F_Cortante = res.Vc1_C / Vu_C_max
                End If
                Dim F1_M As Double = If(res.Rho_1 > 0, Elemento.Rho_L1 / res.Rho_1, Double.MaxValue)
                Dim F2_M As Double = If(res.Rho_2 > 0, Elemento.Rho_L2 / res.Rho_2, Double.MaxValue)
                If .F_Momento > Math.Min(F1_M, F2_M) Then
                    .F_Momento = Math.Min(F1_M, F2_M)
                    If F1_M < F2_M Then
                        .M_Max = res.Mu_1 : .Rho_Req = res.Rho_1 : .Rho_Col = Elemento.Rho_L1
                    Else
                        .M_Max = res.Mu_2 : .Rho_Req = res.Rho_2 : .Rho_Col = Elemento.Rho_L2
                    End If
                End If
            Next
            For Each res In din
                .g_Esf_max_Din = Math.Max(.g_Esf_max_Din, res.qMax)
                If (Elemento.qAdm_Din / .g_Esf_max_Din) < .F_Esf_Din Then
                    .g_adm_Din = Elemento.qAdm_Din
                    .F_Esf_Din = Elemento.qAdm_Din / .g_Esf_max_Din
                End If
                Dim vuAbs_D As Double = Math.Abs(res.Vu_p)
                If vuAbs_D > 0 AndAlso (res.Vc_p / vuAbs_D) < .F_Punzonamiento Then
                    .Vu_Punzonamiento_max = Math.Max(.Vu_Punzonamiento_max, vuAbs_D)
                    .Vc_Punzonamiento = Math.Min(.Vc_Punzonamiento, res.Vc_p)
                    .check_Punzonamiento = res.CumplePunzonamiento
                    .F_Punzonamiento = res.Vc_p / vuAbs_D
                End If
                Dim Vu_C_max As Double = Math.Max(res.Vu1_C, res.Vu3_C)
                If Vu_C_max > 0 AndAlso (res.Vc2_C / Vu_C_max) < .F_Cortante Then
                    .Vu_Cortante_max = Vu_C_max
                    .Vc_Cortante = res.Vc2_C
                    .Check_Cortante = res.CumpleCortante_1 And res.CumpleCortante_3
                    .F_Cortante = res.Vc2_C / Vu_C_max
                End If
                Vu_C_max = Math.Max(res.Vu2_C, res.Vu4_C)
                If Vu_C_max > 0 AndAlso (res.Vc1_C / Vu_C_max) < .F_Cortante Then
                    .Vu_Cortante_max = Vu_C_max
                    .Vc_Cortante = res.Vc1_C
                    .Check_Cortante = res.CumpleCortante_2 And res.CumpleCortante_4
                    .F_Cortante = res.Vc1_C / Vu_C_max
                End If
                Dim F1_M As Double = If(res.Rho_1 > 0, Elemento.Rho_L1 / res.Rho_1, Double.MaxValue)
                Dim F2_M As Double = If(res.Rho_2 > 0, Elemento.Rho_L2 / res.Rho_2, Double.MaxValue)
                If .F_Momento > Math.Min(F1_M, F2_M) Then
                    .F_Momento = Math.Min(F1_M, F2_M)
                    If F1_M < F2_M Then
                        .M_Max = res.Mu_1 : .Rho_Req = res.Rho_1 : .Rho_Col = Elemento.Rho_L1
                    Else
                        .M_Max = res.Mu_2 : .Rho_Req = res.Rho_2 : .Rho_Col = Elemento.Rho_L2
                    End If
                End If
            Next
        End With
        Return o
    End Function

    Private Shared Function ResAleatorio(rnd As Random) As ResultadoZapata
        ' Ceros frecuentes para ejercitar las guardas (sin demanda).
        Dim v = Function(max As Double) If(rnd.NextDouble() < 0.15, 0.0, (rnd.NextDouble() * 2 - 0.3) * max)
        Return New ResultadoZapata With {
            .qMax = v(400), .Vu_p = v(900), .Vc_p = Math.Abs(v(1200)), .CumplePunzonamiento = rnd.Next(2) = 0,
            .Vu1_C = v(300), .Vu2_C = v(300), .Vu3_C = v(300), .Vu4_C = v(300),
            .Vc1_C = Math.Abs(v(400)), .Vc2_C = Math.Abs(v(400)),
            .CumpleCortante_1 = rnd.Next(2) = 0, .CumpleCortante_2 = rnd.Next(2) = 0,
            .CumpleCortante_3 = rnd.Next(2) = 0, .CumpleCortante_4 = rnd.Next(2) = 0,
            .Mu_1 = v(500), .Mu_2 = v(500), .Rho_1 = v(0.006), .Rho_2 = v(0.006)}
    End Function

    <TestMethod>
    Public Sub Resumen_IdenticoAlCodigoOriginal_5000Casos()
        Dim rnd As New Random(20261128)
        For caso = 1 To 5000
            Dim z As New cZapata With {.qAdm_Est = 100 + rnd.NextDouble() * 300, .qAdm_Din = 150 + rnd.NextDouble() * 400,
                                       .Rho_L1 = rnd.NextDouble() * 0.006, .Rho_L2 = rnd.NextDouble() * 0.006}
            Dim est = Enumerable.Range(0, rnd.Next(0, 6)).Select(Function(k) ResAleatorio(rnd)).ToList()
            Dim din = Enumerable.Range(0, rnd.Next(0, 6)).Select(Function(k) ResAleatorio(rnd)).ToList()

            Dim esperado = Referencia(z, est, din)
            Dim r As New ZapataService.ResumenCalculoZapata()
            For Each x In est : r.Acumular(x, z, False) : Next
            For Each x In din : r.Acumular(x, z, True) : Next

            Dim id = $"caso {caso}"
            Assert.AreEqual(esperado.g_Esf_max, r.g_Esf_max, id) : Assert.AreEqual(esperado.g_adm, r.g_adm, id) : Assert.AreEqual(esperado.F_Esf, r.F_Esf, id)
            Assert.AreEqual(esperado.g_Esf_max_Din, r.g_Esf_max_Din, id) : Assert.AreEqual(esperado.g_adm_Din, r.g_adm_Din, id)
            Assert.AreEqual(esperado.F_Esf_Din, r.F_Esf_Din, id)
            Assert.AreEqual(esperado.Vu_Punzonamiento_max, r.Vu_Punzonamiento_max, id) : Assert.AreEqual(esperado.Vc_Punzonamiento, r.Vc_Punzonamiento, id)
            Assert.AreEqual(esperado.check_Punzonamiento, r.check_Punzonamiento, id) : Assert.AreEqual(esperado.F_Punzonamiento, r.F_Punzonamiento, id)
            Assert.AreEqual(esperado.Vu_Cortante_max, r.Vu_Cortante_max, id) : Assert.AreEqual(esperado.Vc_Cortante, r.Vc_Cortante, id)
            Assert.AreEqual(esperado.Check_Cortante, r.Check_Cortante, id) : Assert.AreEqual(esperado.F_Cortante, r.F_Cortante, id)
            Assert.AreEqual(esperado.M_Max, r.M_Max, id) : Assert.AreEqual(esperado.Rho_Req, r.Rho_Req, id)
            Assert.AreEqual(esperado.Rho_Col, r.Rho_Col, id) : Assert.AreEqual(esperado.F_Momento, r.F_Momento, id)
            ' Veredictos de la tabla de reporte, mismas expresiones que el original
            Assert.AreEqual(esperado.g_Esf_max * 0.9 < esperado.g_adm, r.CumpleSueloEst, id)
            Assert.AreEqual(esperado.g_Esf_max_Din * 0.9 < esperado.g_adm_Din, r.CumpleSueloDin, id)
            Assert.AreEqual(esperado.F_Momento > 0.9, r.CumpleFlexion, id)
        Next
    End Sub

    ' ── Cuantía colocada ─────────────────────────────────────────────────

    Private Shared Function ZapataRect() As cZapata
        ' 2.0 (L_b) × 3.0 (L_h), d = 0.425
        Return New cZapata With {.L_b = 2.0, .L_h = 3.0, .e = 0.5, .rec = 0.075, .d = 0.425}
    End Function

    <TestMethod>
    Public Sub Cuantia_UsaElAnchoDelReparto()
        Dim z = ZapataRect()
        ' L2: 10 #5 repartidas en L_b; L1: 14 #5 repartidas en L_h
        ZapataService.ArmarRefuerzoInferior(z, "#5", 199.7, 10, "#5", 199.7, 14)
        Assert.AreEqual(14 * 199.7 / (3.0 * 0.425 * 1000000.0), z.Rho_L1, 1.0E-12, "ρ_L1 con ancho L_h")
        Assert.AreEqual(10 * 199.7 / (2.0 * 0.425 * 1000000.0), z.Rho_L2, 1.0E-12, "ρ_L2 con ancho L_b")
        Assert.AreEqual((2.0 - 0.15) / 10, z.Refuerzos.First(Function(r) r.Direccion = eNumeradores.eDireccionRefuerzo.L2).Espaciamiento, 1.0E-12)
        Assert.AreEqual((3.0 - 0.15) / 14, z.Refuerzos.First(Function(r) r.Direccion = eNumeradores.eDireccionRefuerzo.L1).Espaciamiento, 1.0E-12)
    End Sub

    <TestMethod>
    Public Sub Cuantia_SeRecalculaAlCambiarElRefuerzo()
        ' Antes: ρ se fijaba al generar y editar la tabla no la cambiaba.
        Dim z = ZapataRect()
        ZapataService.ArmarRefuerzoInferior(z, "#5", 199.7, 10, "#5", 199.7, 14)
        Dim rho1 = z.Rho_L1
        ZapataService.ArmarRefuerzoInferior(z, "#5", 199.7, 10, "#6", 284.3, 14)
        Assert.IsTrue(z.Rho_L1 > rho1)
        Assert.AreEqual(2, z.Refuerzos.Count, "no acumula refuerzos")
    End Sub

    <TestMethod>
    Public Sub Cuantia_ZapataCuadrada_IgualQueAntes()
        ' En cuadradas el cambio de ancho no altera nada.
        Dim z As New cZapata With {.L_b = 2.5, .L_h = 2.5, .e = 0.5, .rec = 0.075, .d = 0.425}
        ZapataService.ArmarRefuerzoInferior(z, "#5", 199.7, 12, "#5", 199.7, 12)
        Dim antes = 12 * 199.7 / (2.5 * 0.425 * 1000000.0)
        Assert.AreEqual(antes, z.Rho_L1, 1.0E-12)
        Assert.AreEqual(antes, z.Rho_L2, 1.0E-12)
    End Sub

    <TestMethod>
    Public Sub CalcularZapata_FiltraPorJointYOrdenaEstaticasPrimero()
        Dim z = ZapataRect()
        z.Label_joint = "J1" : z.b = 0.4 : z.h = 0.4 : z.fc = 21 : z.fy = 420
        z.qAdm_Est = 200 : z.qAdm_Din = 300 : z.FD_E = 1.4 : z.FD_D = 1.0
        ZapataService.ArmarRefuerzoInferior(z, "#5", 199.7, 10, "#5", 199.7, 14)
        Dim reac As New List(Of cCombinacionPila) From {
            New cCombinacionPila With {.JointLabel = "J1", .LoadCase = "DIN1", .FZ = 900, .MX = 50, .MY = 20},
            New cCombinacionPila With {.JointLabel = "J1", .LoadCase = "EST1", .FZ = 800, .MX = 10, .MY = 5},
            New cCombinacionPila With {.JointLabel = "J2", .LoadCase = "EST1", .FZ = 999, .MX = 0, .MY = 0}}
        Dim calc = ZapataService.CalcularZapata(z, reac, New HashSet(Of String) From {"EST1"}, New HashSet(Of String) From {"DIN1"}, False, 6)
        Assert.AreEqual(2, calc.Filas.Count)
        Assert.AreEqual("EST1", calc.Filas(0).Reaccion.LoadCase) : Assert.IsFalse(calc.Filas(0).EsDinamica)
        Assert.AreEqual("DIN1", calc.Filas(1).Reaccion.LoadCase) : Assert.IsTrue(calc.Filas(1).EsDinamica)
        Assert.AreEqual(2, z.Resultados.Count)
        Assert.AreEqual(1, z.Lista_Combinaciones_Estaticas.Count)
        Assert.IsTrue(calc.Resumen.g_Esf_max > 0)
    End Sub

End Class
