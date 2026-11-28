Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' El motor de fibras (EvalFibras, vía EjeNeutroBajoCurvatura10) respeta el fy propio de cada barra
''' (malla 490 MPa), igual que el DI y CalcularEjeNeutroDadoP. Fy = 0 = el fy general, como siempre.
''' </summary>
<TestClass>
Public Class FibrasFyPorBarraTests

    ' Muro 0.20 × 2.00 m con barras a lo largo; curvatura alta para que el acero en tracción fluya.
    Private Shared Function Barras(fy As Single) As List(Of RefuerzoSimple)
        Dim l As New List(Of RefuerzoSimple)
        Dim a = Funciones_00_Varias.AreaRefuerzo("#5")
        For k = 0 To 9
            Dim y = -0.95F + k * 0.21F
            For Each x In {-0.06F, 0.06F}
                l.Add(New RefuerzoSimple(l.Count, "#5", 15.9F, a, x, y) With {.Fy = fy})
            Next
        Next
        Return l
    End Function

    Private Shared Function Momento(barras As List(Of RefuerzoSimple)) As Single
        Dim M As Single, ecc As Single, ems As Single, ok As Boolean
        Funciones_10_AnalisisSeccion.EjeNeutroBajoCurvatura10(0.2F, 2.0F, 0.0001F, barras, 28, 420, 200000, 28, 0.002F, 0.005F,
                                                              500, 0.004F, M, ecc, ems, ok)
        Assert.IsTrue(ok, "debe haber equilibrio")
        Assert.IsTrue(ems > 0.0021, "el acero en tracción tiene que fluir para que fy importe")
        Return M
    End Function

    <TestMethod>
    Public Sub FyCeroEsElGeneralYFyPropioCambiaElMomento()
        Dim m0 = Momento(Barras(0))
        Dim m420 = Momento(Barras(420))
        Dim m490 = Momento(Barras(490))
        Assert.AreEqual(m0, m420, 0.0001, "Fy = 0 usa el fy general (420)")
        Assert.IsTrue(m490 > m420 * 1.03, $"con 490 MPa el momento sube ({m420:F1} → {m490:F1})")
    End Sub

End Class
