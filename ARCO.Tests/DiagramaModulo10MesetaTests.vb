Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Meseta de compresión y φ en los motores del módulo 10 (sección rotada
''' θ ≠ 0 y circular), alineados con el motor rectangular (2026-11-27), y la
''' función única PhiFlexoCompresion.
''' </summary>
<TestClass>
Public Class DiagramaModulo10MesetaTests

    ' ── φ único ──────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Phi_CompresionYTransicionYTraccion()
        Dim ey = 420.0 / 200000.0   ' 0.0021
        Assert.AreEqual(0.65F, PhiFlexoCompresion(-0.003, ey), "barra comprimida: 0.65 (antes Math.Abs subía φ)")
        Assert.AreEqual(0.65F, PhiFlexoCompresion(ey, ey))
        Assert.AreEqual(0.9F, PhiFlexoCompresion(0.005, ey))
        Assert.AreEqual(0.9F, PhiFlexoCompresion(0.012, ey))
        ' mitad de la transición
        Assert.AreEqual(0.775F, PhiFlexoCompresion((ey + 0.005) / 2, ey), 0.0001F)
    End Sub

    <TestMethod>
    Public Sub Phi_NuncaPasaDe090()
        ' El motor rectangular viejo cerraba en 2.5·εy = 0.00525: en 0.0052 daba 0.92.
        Dim ey = 420.0 / 200000.0
        Assert.AreEqual(0.9F, PhiFlexoCompresion(0.0052, ey))
    End Sub

    ' ── Secciones ────────────────────────────────────────────────────────

    ' Columna 0.40 × 0.60, 10 #6 en el perímetro.
    Private Shared Function BarrasRect() As List(Of RefuerzoSimple)
        Dim l As New List(Of RefuerzoSimple)
        For Each y In {-0.24F, 0.24F}
            For Each x In {-0.14F, 0.0F, 0.14F}
                l.Add(New RefuerzoSimple(1, "#6", 19.1F, 284.3F, x, y))
            Next
        Next
        For Each x In {-0.14F, 0.14F}
            For Each y In {-0.08F, 0.08F}
                l.Add(New RefuerzoSimple(1, "#6", 19.1F, 284.3F, x, y))
            Next
        Next
        Return l
    End Function

    Private Shared Function BarrasCirc(d As Single, n As Integer) As List(Of RefuerzoSimple)
        Dim l As New List(Of RefuerzoSimple)
        Dim r = d / 2 - 0.06F
        For i = 0 To n - 1
            Dim a = 2 * Math.PI * i / n
            l.Add(New RefuerzoSimple(1, "#6", 19.1F, 284.3F, CSng(r * Math.Cos(a)), CSng(r * Math.Sin(a))))
        Next
        Return l
    End Function

    Private Shared Sub VerificarMeseta(d As DatosDI10, factorTope As Single, etiqueta As String, Optional phiC As Single = 0.65F)
        Dim tope = factorTope * d.P0
        Assert.AreEqual(tope, d.Pn(0), tope * 0.001F, $"{etiqueta}: el primer punto es el tope, no P0")
        Assert.AreEqual(0.0F, d.Mn(0))
        Assert.AreEqual(tope, d.Pn(1), tope * 0.001F, $"{etiqueta}: la meseta es horizontal")
        Assert.IsTrue(d.Mn(1) > 0, $"{etiqueta}: el extremo de la meseta tiene momento")
        Assert.AreEqual(phiC * tope, d.PhiPn(1), tope * 0.001F, $"{etiqueta}: meseta φ horizontal")
        For i = 1 To d.Pn.Count - 1
            Assert.IsTrue(d.Pn(i) <= d.Pn(i - 1) + 1.0F, $"{etiqueta}: Pn sube en el punto {i}")
        Next
    End Sub

    <TestMethod>
    Public Sub Rotada_MesetaHorizontalEn080P0()
        Dim d = DI_Rectangular10(0.4F, 0.6F, BarrasRect(), 28, 420, 200000, 0.04F, CSng(Math.PI / 6))
        VerificarMeseta(d, 0.8F, "rotada 30°")
    End Sub

    <TestMethod>
    Public Sub Circular_MesetaHorizontalEn085P0()
        ' Espiral (por defecto): 0.85·P₀ con φc = 0.75 (antes 0.65, mezclaba casos).
        Dim d = DI_Circular10(0.8F, BarrasCirc(0.8F, 12), 28, 420, 200000, 0)
        VerificarMeseta(d, 0.85F, "circular espiral", 0.75F)
    End Sub

    <TestMethod>
    Public Sub Circular_EstribosCerrados_MesetaEn080P0()
        Dim d = DI_Circular10(0.8F, BarrasCirc(0.8F, 12), 28, 420, 200000, 0, espiral:=False)
        VerificarMeseta(d, 0.8F, "circular estribos", 0.65F)
    End Sub

    <TestMethod>
    Public Sub Phi_Espiral_CompresionYTransicion()
        Dim ey = 420.0 / 200000.0
        Assert.AreEqual(0.75F, PhiFlexoCompresion(-0.003, ey, espiral:=True))
        Assert.AreEqual(0.75F, PhiFlexoCompresion(ey, ey, espiral:=True))
        Assert.AreEqual(0.9F, PhiFlexoCompresion(0.005, ey, espiral:=True))
        Dim medio = (ey + 0.005) / 2
        Assert.AreEqual(0.825F, PhiFlexoCompresion(medio, ey, espiral:=True), 0.0001F)
    End Sub

    <TestMethod>
    Public Sub P0_EsElTeorico_EnLasDosRutas()
        Dim barras = BarrasRect()
        Dim ast = barras.Sum(Function(b) b.Asb) / 1000000.0F
        Dim p0 = (0.85F * 28 * (0.24F - ast) + 420 * ast) * 1000
        Dim d0 = DI_Rectangular10(0.4F, 0.6F, barras, 28, 420, 200000, 0.04F, 0)
        Dim d30 = DI_Rectangular10(0.4F, 0.6F, barras, 28, 420, 200000, 0.04F, CSng(Math.PI / 6))
        Assert.AreEqual(p0, d0.P0, 1.0F, "θ = 0 mostraba 0.8·P0 rotulado como P0")
        Assert.AreEqual(p0, d30.P0, 1.0F)
        Assert.AreEqual(0.65F * 0.8F * p0, d0.PhiP0, 1.0F)
    End Sub

    <TestMethod>
    Public Sub Rotada_AngulosPequenos_CoincideConElMotorPrincipal()
        ' θ = 0.5° usa la ruta rotada (grilla); θ = 0 el motor principal.
        ' El tope y el máximo φMn deben coincidir dentro de la discretización.
        Dim barras = BarrasRect()
        Dim d0 = DI_Rectangular10(0.4F, 0.6F, barras, 28, 420, 200000, 0.04F, 0)
        Dim dR = DI_Rectangular10(0.4F, 0.6F, barras, 28, 420, 200000, 0.04F, CSng(0.5 * Math.PI / 180))
        Assert.AreEqual(d0.Pn(0), dR.Pn(0), d0.Pn(0) * 0.002F)
        Dim m0 = d0.PhiMn.Max(), mR = dR.PhiMn.Max()
        Assert.AreEqual(m0, mR, m0 * 0.05F, $"φMn máx: motor {m0:F1} vs rotada {mR:F1}")
    End Sub

End Class
