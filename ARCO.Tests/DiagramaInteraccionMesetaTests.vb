Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Zona de compresión del diagrama de interacción rectangular
''' (Funcion_Diagrama_Interaccion, usado por muros, columnas y vigas de
''' fundación). NSR-10 C.10.3.6 limita Pn ≤ 0.80·P₀: es una meseta HORIZONTAL.
''' Hasta 2026-11-27 el barrido empezaba en c = H; en un muro Pn(H) ≈ 0.72·P₀,
''' el recorte no actuaba y el tope (0, 0.8·P₀) se unía con una diagonal.
''' </summary>
<TestClass>
Public Class DiagramaInteraccionMesetaTests

    ' Muro 0.20 × 3.00 m, f'c 28, #5 cada 0.20 m en dos capas.
    Private Shared Function Muro() As (Mn As List(Of Single), Pn As List(Of Single), PhiMn As List(Of Single), PhiPn As List(Of Single), P0 As Single)
        Dim barras As New List(Of RefuerzoSimple)
        Dim y As Single = -1.45F
        While y <= 1.45F + 0.0001F
            barras.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, -0.06F, y))
            barras.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, 0.06F, y))
            y += 0.2F
        End While
        Dim As_m2 = barras.Sum(Function(b) b.Asb) / 1000000.0F
        Dim p0 = (0.85F * 28 * (0.6F - As_m2) + 420 * As_m2) * 1000
        Dim r = Funcion_Diagrama_Interaccion(0.2F, 3.0F, barras, 28, 420, 200000, 0)
        Return (r.Item3, r.Item4, r.Item1, r.Item2, p0)
    End Function

    <TestMethod>
    Public Sub Meseta_EsHorizontalYLlegaAMomentoPositivo()
        Dim d = Muro()
        Dim pnMax = 0.8F * d.P0
        Assert.AreEqual(pnMax, d.Pn(0), 1.0F, "tope = 0.8·P0 con M = 0")
        Assert.AreEqual(0.0F, d.Mn(0))
        ' El segundo punto sigue en 0.8·P0 (horizontal) pero con M > 0.
        Assert.AreEqual(pnMax, d.Pn(1), 1.0F, "la meseta debe ser horizontal")
        Assert.IsTrue(d.Mn(1) > 0, "el extremo de la meseta tiene momento")
    End Sub

    <TestMethod>
    Public Sub NingunPuntoSuperaLaMeseta_YNoHayPico()
        Dim d = Muro()
        Dim pnMax = 0.8F * d.P0
        Assert.IsTrue(d.Pn.All(Function(p) p <= pnMax + 1.0F))
        ' Pn no crece después de la meseta (de arriba hacia abajo).
        For i = 1 To d.Pn.Count - 1
            Assert.IsTrue(d.Pn(i) <= d.Pn(i - 1) + 1.0F, $"Pn sube en el punto {i}: {d.Pn(i - 1)} → {d.Pn(i)}")
        Next
    End Sub

    <TestMethod>
    Public Sub MesetaPhi_Es065Por08P0_Horizontal()
        Dim d = Muro()
        Dim tope = 0.65F * 0.8F * d.P0
        Assert.AreEqual(tope, d.PhiPn(0), 1.0F)
        Assert.AreEqual(tope, d.PhiPn(1), 1.0F)
        Assert.IsTrue(d.PhiMn(1) > 0)
    End Sub

    <TestMethod>
    Public Sub PuntoBajoLaMeseta_Cumple()
        ' Demanda dentro de la meseta: P = 0.98·tope, M = mitad del extremo de
        ' la meseta. Con la diagonal vieja ese punto quedaba FUERA (C/D < 1).
        Dim d = Muro()
        Dim tope = 0.65F * 0.8F * d.P0
        Dim cd = MuroService.FactorInteraccionDireccion(0.5F * d.PhiMn(1), 0.98F * tope, d.PhiMn, d.PhiPn)
        Assert.IsTrue(cd >= 1.0F, $"C/D = {cd}")
    End Sub

    <TestMethod>
    Public Sub Muros_DiagramaGuardadoViejo_SeReemplazaPorElDelMotorUnico()
        ' Un .esm calculado antes de la meseta trae listas con la diagonal.
        ' ActualizarDiagramaYFactor (lo usan Información Muro y "Ver Diagrama
        ' P-M") debe dejar exactamente lo que da Funcion_Diagrama_Interaccion,
        ' el mismo motor de "Ver Sección Muro" (SRectangular).
        Dim barras As New List(Of RefuerzoSimple)
        Dim y As Single = -1.45F
        While y <= 1.45F + 0.0001F
            barras.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, -0.06F, y))
            barras.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, 0.06F, y))
            y += 0.2F
        End While
        Dim sec As New SeccionMuro With {.Piso = "P1", .tw_Planos = 0.2F, .Lw_Planos = 3.0F, .fc = 28}
        sec.ListaRefuerzoCompleto_Top.AddRange(barras)
        sec.ListaRefuerzoCompleto_Bot.AddRange(barras)
        sec.Lista_Mn_Top = New List(Of Single) From {0, 999}          ' "viejo"
        sec.Lista_Pn_Top = New List(Of Single) From {1, 2}

        MuroService.ActualizarDiagramaYFactor(sec, New List(Of String))

        Dim ref = Funcion_Diagrama_Interaccion(0.2F, 3.0F, barras, 28, MuroService.FY_DIAGRAMA_MUROS, 200000, 0)
        CollectionAssert.AreEqual(ref.Item1, sec.Lista_Mn_Top)
        CollectionAssert.AreEqual(ref.Item2, sec.Lista_Pn_Top)
        CollectionAssert.AreEqual(ref.Item1, sec.Lista_Mn_Bot)
        Assert.AreEqual(sec.Lista_Pn_Top(0), sec.Lista_Pn_Top(1), 1.0F, "meseta horizontal en el diagrama de muros")
    End Sub

End Class
