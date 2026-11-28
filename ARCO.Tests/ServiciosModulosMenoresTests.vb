Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' EscaleraService, MNEService y VigaFundacionService (2026-11-28). La
''' equivalencia con el código anterior se verificó aparte, bit a bit, contra el
''' ejecutable de f21379d (140 casos). Aquí: casos a mano y los invariantes.
''' </summary>
<TestClass>
Public Class ServiciosModulosMenoresTests

    ' ── Escaleras ────────────────────────────────────────────────────────

    Private Shared Function Escalera() As Proyecto_Escaleras
        Return New Proyecto_Escaleras With {
            .fc = 21, .fy = 420, .C_Imp = 1.5, .C_Viv = 3, .P_ConR = 24, .P_Con = 22,
            .Huella = 0.28, .Contrahuella = 0.175, .N_Peldanos = 10, .L_Peldanos = 2.8,
            .L_Descanso = 1.2, .L_Total = 4.0, .A_Escalera = 1.2, .A_Estudio = 1.0,
            .Recubrimiento = 0.03, .h = 0.15}
    End Function

    <TestMethod>
    Public Sub Escalera_CargasACalculadasAMano()
        Dim p = Escalera()
        Dim w = EscaleraService.CalcularCargas(p)
        Dim losa = 0.15 * 24 * 1.0                         ' 3.6
        Dim impPeld = 1.5 * 1.0 * (0.28 + 0.175) / 0.28    ' 2.4375
        Dim wpp = losa / Math.Cos(Math.Atan(0.175 / 0.28)) + impPeld
        Assert.AreEqual(CSng(1.2 * wpp + 1.6 * 3), p.Wu_Inclinada, 0.001F)
        Assert.AreEqual(CSng(1.2 * 3.6 + 1.2 * 1.5 + 1.6 * 3), p.Wu_Descanso, 0.001F)
        Assert.AreEqual(CSng(wpp + 3), w.WservInclinada, 0.001F)
        Assert.AreEqual(CSng(3.6 + 1.5 + 3), w.WservDescanso, 0.001F)
    End Sub

    <TestMethod>
    Public Sub Escalera_CadenaCompleta_Consistente()
        Dim p = Escalera()
        Dim w = EscaleraService.CalcularCargas(p)
        EscaleraService.CalcularDiagramas(p, 50)
        Assert.AreEqual(p.Abscisas.Count, p.Momentos.Count)
        Assert.IsTrue(p.Abscisas.Count >= 51)
        EscaleraService.CalcularFlexion(p)
        Assert.AreEqual(Math.Round(p.Momentos.Max(), 2), CDbl(p.Mu), 0.0001)
        EscaleraService.CalcularCortante(p)
        Assert.AreEqual(CSng(0.75 * 0.17 * Math.Sqrt(21) * 1000 * 0.12 * 1.0), p.Vc, 0.01F)
        EscaleraService.CalcularDeflexiones(p, w.WservInclinada, w.WservDescanso)
        Assert.IsTrue(p.Delta_Inmediata > 0)
        Assert.AreEqual(2.0F * p.Delta_Inmediata, p.Delta_LP, 0.0001F)
        Assert.AreEqual(4.0F / 240.0F * 1000.0F, p.Delta_Adm_480, 0.001F, "no susceptible → L/240")
    End Sub

    <TestMethod>
    Public Sub Escalera_DobleRefuerzo_RepartoDeRetraccion()
        Dim p = Escalera()
        p.h = 0.22   ' ≥ 0.20 → doble capa
        EscaleraService.EvaluarDobleRefuerzo(p, 71.0F, 71.0F)
        Assert.IsTrue(p.RequiereDobleRefuerzo)
        Assert.AreEqual(0.0009F * 1.0F * 0.22F * 1000000.0F, p.Acero_Temperatura, 0.01F, "mitad de 0.0018 por capa")
        Assert.AreEqual(CSng(Math.Round(Math.Min(0.45F, 71.0F / p.Acero_Temperatura), 2)), p.S_Temperatura)
        ' −1 = sin barra elegida: no toca la separación
        p.S_Temperatura = 123
        EscaleraService.EvaluarDobleRefuerzo(p, -1, -1)
        Assert.AreEqual(123.0F, p.S_Temperatura)
    End Sub

    ' ── Muros no estructurales ───────────────────────────────────────────

    Private Shared Function Mne(b As Single, sinInyectar As Boolean) As Proyecto_MNE
        Return New Proyecto_MNE With {
            .Aa = 0.2, .Imp = 1, .Sa = 0.6, .As_ = 0.25, .Rp = 1.5, .ap = 1, .fm = 10,
            .Peso_Especifico = 20, .B = b, .B_Efect = MNEService.EspesorEfectivo(b, sinInyectar),
            .N_Pisos = 4, .Hx = 2.5, .Heq = 7.5}
    End Function

    <TestMethod>
    Public Sub Mne_EspesorEfectivo()
        Assert.AreEqual(0.071F, MNEService.EspesorEfectivo(0.12F, True))
        Assert.AreEqual(0.066F, MNEService.EspesorEfectivo(0.1F, True))
        Assert.AreEqual(0.09F, MNEService.EspesorEfectivo(0.15F, True))
        Assert.AreEqual(0.12F, MNEService.EspesorEfectivo(0.12F, False))
    End Sub

    <TestMethod>
    Public Sub Mne_FormulasDeCalcular_SimplementeApoyadoYDIgualBMedios()
        ' Confirmado por el ingeniero (2026-11-28): Mu = Fp·hw/8 y Vu = Fp/2
        ' también sin inyectar; d = B/2.
        For Each sinIny In {False, True}
            Dim p = Mne(0.12F, sinIny)
            Dim hn = MNEService.Calcular(p, New List(Of Single) From {2.5F, 2.5F, 2.5F, 2.5F}, 71.0F)
            Assert.AreEqual(10.0F, hn, 0.0001F)
            For Each n In p.Lista_Divisorios
                Assert.AreEqual(n.Fp * n.Hw / 8, n.Mu, 0.0001F)
                Assert.AreEqual(n.Fp / 2, n.Vu, 0.0001F)
                Dim aRef = Funciones_00_Varias.DiseñoFlexion(420, 10, 1000, 120, 60, n.Mu, 1.4F / 420, CSng(0.25 * Math.Sqrt(10) / 420))
                Assert.AreEqual(aRef, n.Acero, 0.0001F, "d = B/2")
            Next
        Next
    End Sub

    <TestMethod>
    Public Sub Mne_Antepechos_De06A20()
        Dim p = Mne(0.12F, False)
        MNEService.Calcular(p, New List(Of Single) From {2.5F, 2.5F}, 71.0F)
        Assert.AreEqual(0.6F, p.Lista_Antepechos.First().Altura, 0.0001F)
        Assert.IsTrue(p.Lista_Antepechos.Last().Altura > 1.85F, "llega a ~2.0 (antes el combo cortaba en 1.7)")
        Assert.AreEqual(1.6F, p.Vu_Antepecho)
    End Sub

    <TestMethod>
    Public Sub Mne_LaBarraSoloCambiaLaSeparacion()
        ' Antes, cambiar la barra recalculaba con OTRAS fórmulas.
        Dim p3 = Mne(0.12F, True), p4 = Mne(0.12F, True)
        Dim alt = New List(Of Single) From {2.6F, 2.6F, 2.6F}
        MNEService.Calcular(p3, alt.ToList(), 71.0F)
        MNEService.Calcular(p4, alt.ToList(), 129.4F)
        For i = 0 To p3.Lista_Divisorios.Count - 1
            Assert.AreEqual(p3.Lista_Divisorios(i).Mu, p4.Lista_Divisorios(i).Mu)
            Assert.AreEqual(p3.Lista_Divisorios(i).Acero, p4.Lista_Divisorios(i).Acero)
            Assert.AreEqual(p3.Lista_Divisorios(i).Separacion * 129.4F / 71.0F, p4.Lista_Divisorios(i).Separacion, 0.0001F)
        Next
    End Sub

    ' ── Vigas de fundación ───────────────────────────────────────────────

    <TestMethod>
    Public Sub VigaFundacion_CDyRequisitos()
        Dim vf As New cVigaFundacion With {.B = 0.3, .H = 0.4, .L = 6.0, .Recubrimiento = 0.05, .fc = 21, .fy = 420,
                                           .BarraSup = "#5", .CantSup = 2, .BarraInf = "#5", .CantInf = 2,
                                           .Pu = 100, .SepEstribo = 0.15}
        Dim mn As List(Of Single) = Nothing, pn As List(Of Single) = Nothing
        VigaFundacionService.CalcularViga(vf, mn, pn)
        Assert.IsTrue(vf.Calculado)
        Assert.AreEqual(vf.PhiPn_Max / 100, vf.CD_Comp, 0.000001)
        Assert.AreEqual(Math.Abs(vf.PhiPn_Min) / 100, vf.CD_Trac, 0.000001)
        Assert.AreEqual(-0.9 * 420 * 4 * Funciones_00_Varias.AreaRefuerzo("#5") / 1000, vf.PhiPn_Min, 0.5, "φPmin = −0.9·fy·As")
        Assert.IsTrue(vf.CumpleDim, "0.40 ≥ 6/20 = 0.30")
        Assert.IsTrue(vf.CumpleEstribo, "0.15 ≤ min(0.15, 0.30)")
        Assert.AreEqual(vf.CumpleDim AndAlso vf.CumpleCuantia AndAlso vf.CumpleEstribo, vf.CumpleNormativo)
    End Sub

    <TestMethod>
    Public Sub VigaFundacion_SinCarga_CDTope()
        Dim vf As New cVigaFundacion With {.Pu = 0}
        Dim mn As List(Of Single) = Nothing, pn As List(Of Single) = Nothing
        VigaFundacionService.CalcularViga(vf, mn, pn)
        Assert.AreEqual(9.99, vf.CD_Comp) : Assert.AreEqual(9.99, vf.CD_Trac)
    End Sub

End Class
