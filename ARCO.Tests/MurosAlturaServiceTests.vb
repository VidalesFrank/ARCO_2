Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.LaboratorioEB

''' <summary>
''' Lectura de los muros en altura: salto entre pisos, índices por sección, matriz muro × piso
''' (mapa de calor del dashboard y alzado de la planta) y derivas por piso desde los desplazamientos.
''' </summary>
<TestClass>
Public Class MurosAlturaServiceTests

    Private Shared Function Sec(piso As String, z As Double, Optional flexo As Double = Double.NaN,
                                Optional cortante As Single = 0, Optional h As Double = 3) As SeccionMuro
        Dim s As New SeccionMuro With {.Piso = piso, .Coor_Z_Bot = z, .Coor_Z_Top = z + h, .F_Cortante = cortante}
        If Not Double.IsNaN(flexo) Then
            s.Factor_Demanda_Flexo_Top = CSng(flexo) : s.Factor_Demanda_Flexo_Bot = CSng(flexo)
        End If
        Return s
    End Function

    Private Shared Function MuroCon(label As String, dir As eNumeradores.eDireccion, ParamArray secs As SeccionMuro()) As Muro
        Dim m As New Muro With {.Label = label, .Name = label, .Direccion = dir}
        m.Lista_Secciones.AddRange(secs)
        Return m
    End Function

    ' ── Salto ──

    <TestMethod>
    Public Sub Salto_UmbralDel30PorCiento()
        Assert.AreEqual(1, MurosAlturaService.Salto(1.3, 1.0), "sube 30 %")
        Assert.AreEqual(0, MurosAlturaService.Salto(1.29, 1.0))
        Assert.AreEqual(-1, MurosAlturaService.Salto(0.7, 1.0), "baja 30 %")
        Assert.AreEqual(0, MurosAlturaService.Salto(0.71, 1.0))
    End Sub

    <TestMethod>
    Public Sub Salto_RecortaEnLaEscalaYSinDatoEsCero()
        Assert.AreEqual(0, MurosAlturaService.Salto(5.0, 2.5), "por encima de 2.0 los dos valen lo mismo")
        Assert.AreEqual(-1, MurosAlturaService.Salto(1.2, 5.0), "5.0 cuenta como 2.0: 1.2/2.0 = −40 %")
        Assert.AreEqual(0, MurosAlturaService.Salto(Double.NaN, 1.0))
        Assert.AreEqual(0, MurosAlturaService.Salto(1.0, Double.NaN))
    End Sub

    ' ── Índices ──

    <TestMethod>
    Public Sub Indice_PeorEsElMinimoYCortanteSinCalculoNoCuenta()
        Dim s = Sec("P1", 0, flexo:=1.4, cortante:=0.95F)
        Assert.AreEqual(0.95, MurosAlturaService.Indice(s, MurosAlturaService.eIndice.Peor).Valor, 0.000001)
        Dim s99 = Sec("P1", 0, flexo:=1.4, cortante:=99)
        Assert.AreEqual(1.4, MurosAlturaService.Indice(s99, MurosAlturaService.eIndice.Peor).Valor, 0.000001, "99 = sin cálculo de cortante")
        Assert.IsTrue(Double.IsNaN(MurosAlturaService.Indice(s99, MurosAlturaService.eIndice.Cortante).Valor))
    End Sub

    <TestMethod>
    Public Sub Indice_EBNoRequeridoNoEsSinDatoNiNoCumple()
        Dim c = MurosAlturaService.Indice(Sec("P1", 0, flexo:=1.0), MurosAlturaService.eIndice.EB)
        Assert.IsTrue(c.NoRequiere)
        Assert.IsFalse(c.Valido)
        Assert.IsFalse(c.NoCumple)
    End Sub

    <TestMethod>
    Public Sub Indice_EBRequeridoEsElPeorAshDeLosExtremosQueRequieren()
        Dim s = Sec("P1", 0)
        s.Req_EB_I_Bot_Esp = True : s.EB_I_Bot.RefH_Req = 2 : s.EB_I_Bot.RefH.Acero_T = 1.6F
        s.EB_D_Bot.RefH_Req = 2 : s.EB_D_Bot.RefH.Acero_T = 0.2F        ' no requerido: no cuenta
        Dim c = MurosAlturaService.Indice(s, MurosAlturaService.eIndice.EB)
        Assert.AreEqual(0.8, c.Valor, 0.000001)
        Assert.IsTrue(c.NoCumple)
    End Sub

    <TestMethod>
    Public Sub NoCumple_RedondeaComoLaTabla()
        Dim c As New MurosAlturaService.Celda With {.HaySeccion = True, .Valor = 0.8999999}
        Assert.IsFalse(c.NoCumple, "se muestra 0.90: cumple")
        c.Valor = 0.894
        Assert.IsTrue(c.NoCumple)
    End Sub

    ' ── Matriz ──

    <TestMethod>
    Public Sub Matriz_PisosPorCotaYMurosXAntesQueYEnOrdenNatural()
        Dim ms = {MuroCon("MW10", eNumeradores.eDireccion.X, Sec("P2", 3, 1.0), Sec("P1", 0, 1.0)),
                  MuroCon("MY1", eNumeradores.eDireccion.Y, Sec("P1", 0, 1.0)),
                  MuroCon("MW2", eNumeradores.eDireccion.X, Sec("P1", 0, 1.0), Sec("P3", 6, 1.0))}
        Dim mz = MurosAlturaService.Matriz(ms, MurosAlturaService.eIndice.Flexo)
        CollectionAssert.AreEqual({"P1", "P2", "P3"}, mz.Pisos.Select(Function(p) p.Nombre).ToArray())
        CollectionAssert.AreEqual({"MW2", "MW10", "MY1"}, mz.Muros.Select(Function(m) m.Label).ToArray())
        Assert.IsFalse(mz.Celdas(0, 1).HaySeccion, "MW2 no tiene P2")
        Assert.IsTrue(mz.Celdas(0, 2).HaySeccion)
    End Sub

    <TestMethod>
    Public Sub Matriz_ElSaltoSeMideContraElPisoDeAbajoConDato()
        Dim m = MuroCon("M1", eNumeradores.eDireccion.X,
                        Sec("P1", 0, 1.5), Sec("P2", 3), Sec("P3", 6, 1.0), Sec("P4", 9, 1.05))
        Dim mz = MurosAlturaService.Matriz({m}, MurosAlturaService.eIndice.Flexo)
        Assert.AreEqual(0, mz.Celdas(0, 0).Salto, "el piso más bajo no tiene contra qué compararse")
        Assert.IsFalse(mz.Celdas(0, 1).Valido, "P2 sin dato")
        Assert.AreEqual(-1, mz.Celdas(0, 2).Salto, "P3 (1.0) contra P1 (1.5): −33 %")
        Assert.AreEqual(0, mz.Celdas(0, 3).Salto)
        Assert.AreEqual(1, mz.Contar(Function(c) c.Salto < 0))
    End Sub

    <TestMethod>
    Public Sub Matriz_SinMurosNoRevienta()
        Dim mz = MurosAlturaService.Matriz(Nothing, MurosAlturaService.eIndice.Peor)
        Assert.AreEqual(0, mz.Muros.Count)
        Assert.AreEqual(0, mz.Contar(Function(c) c.NoCumple))
    End Sub

    ' ── Derivas ──

    Private Shared Function PisosDe3m(n As Integer) As List(Of MurosAlturaService.PisoAltura)
        Return Enumerable.Range(1, n).Select(Function(i) New MurosAlturaService.PisoAltura With {
                                                 .Nombre = $"P{i}", .ZBot = 3 * (i - 1), .ZTop = 3 * i}).ToList()
    End Function

    <TestMethod>
    Public Sub Derivas_DesdeDesplazamientos_EnvolventeYPorCaso()
        Dim u = {0.0, 0.006, 0.018, 0.033}       ' base, P1, P2, P3
        Dim t As New TablaDesplazLab With {.Hoja = "Story Max Over Avg Displacements", .Magnitud = MagnitudTablaDesplaz.Desplazamiento}
        For i = 3 To 1 Step -1                   ' ETABS: de arriba hacia abajo
            t.Agregar("SX", "X", $"P{i}", u(i))
            t.Agregar("SX2", "X", $"P{i}", u(i) / 2)
        Next
        Dim d = MurosAlturaService.Derivas(t, "X", PisosDe3m(3))
        Assert.AreEqual(3, d.Count)
        Assert.AreEqual(0.002, d(0).Deriva, 0.0000001, "P1 descansa en U = 0")
        Assert.AreEqual(0.004, d(1).Deriva, 0.0000001)
        Assert.AreEqual(0.005, d(2).Deriva, 0.0000001)
        Assert.IsTrue(d.All(Function(x) x.Caso = "SX"), "gobierna el caso mayor")
        Dim d2 = MurosAlturaService.Derivas(t, "X", PisosDe3m(3), "SX2")
        Assert.AreEqual(0.0025, d2(2).Deriva, 0.0000001)
        Assert.AreEqual(0, MurosAlturaService.Derivas(t, "Y", PisosDe3m(3)).Count, "sin datos en Y")
    End Sub

    <TestMethod>
    Public Sub Derivas_PisoDeLaTablaSinMurosSirveDeApoyo()
        ' Sótano S1 en ETABS sin muros: P1 se mide contra S1, no contra cero.
        Dim t As New TablaDesplazLab With {.Hoja = "Story Max Over Avg Displacements", .Magnitud = MagnitudTablaDesplaz.Desplazamiento}
        t.Agregar("SX", "X", "P1", 0.01)
        t.Agregar("SX", "X", "S1", 0.004)
        Dim d = MurosAlturaService.Derivas(t, "X", PisosDe3m(1))
        Assert.AreEqual(0.002, d.Single().Deriva, 0.0000001)
    End Sub

    <TestMethod>
    Public Sub Derivas_StoryDriftsSeUsaTalCualYPisosSinDatoSeOmiten()
        Dim t As New TablaDesplazLab With {.Hoja = "Story Drifts", .Magnitud = MagnitudTablaDesplaz.DerivaEntrepiso}
        t.Agregar("SY", "Y", "P2", 0.0071)
        t.Agregar("SY", "Y", "P1", 0.0042)
        Dim d = MurosAlturaService.Derivas(t, "Y", PisosDe3m(3))
        CollectionAssert.AreEqual({"P1", "P2"}, d.Select(Function(x) x.Piso).ToArray(), "P3 no está en la tabla")
        Assert.AreEqual(0.0071, d(1).Deriva, 0.0000001)
    End Sub

End Class
