Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Malla electrosoldada en el diagrama P-M de muros (2026-11-28) y el nombre
''' "D-084" del combo, que lanzaba excepción al guardar.
''' </summary>
<TestClass>
Public Class MuroMallaDiagramaTests

    Private Shared Function Seccion(malla As String, capas As Integer) As SeccionMuro
        Dim s As New SeccionMuro With {.Piso = "P1", .tw_Planos = 0.15F, .Lw_Planos = 3.0F, .fc = 28}
        s.Malla.Malla = malla
        s.Malla.Tipo_Malla = MuroService.StringToMallaTipo(malla)
        s.Malla.Capas = capas
        Return s
    End Function

    <TestMethod>
    Public Sub StringToMallaTipo_AceptaConYSinCero()
        Assert.AreEqual(eNumeradores.MallaTipo.D_84, MuroService.StringToMallaTipo("D-084"), "el combo ofrece D-084")
        Assert.AreEqual(eNumeradores.MallaTipo.D_84, MuroService.StringToMallaTipo("D-84"))
        Assert.AreEqual(eNumeradores.MallaTipo.D_335, MuroService.StringToMallaTipo("D-335"))
        Assert.AreEqual(eNumeradores.MallaTipo.None, MuroService.StringToMallaTipo("None"))
        Assert.AreEqual(eNumeradores.MallaTipo.None, MuroService.StringToMallaTipo(Nothing))
    End Sub

    <TestMethod>
    Public Sub StringToMallaTipo_TodasLasDelCombo()
        For Each t In {"None", "D-084", "D-106", "D-131", "D-158", "D-188", "D-221", "D-257", "D-295", "D-335"}
            MuroService.StringToMallaTipo(t)   ' no debe lanzar
        Next
    End Sub

    <TestMethod>
    <ExpectedException(GetType(ArgumentOutOfRangeException))>
    Public Sub StringToMallaTipo_DesconocidaEsError()
        MuroService.StringToMallaTipo("D-999")
    End Sub

    <TestMethod>
    Public Sub BarrasMalla_AreaTotalIgualALaDeLaCuantia()
        ' D-188, 2 capas, Lw = 3 m → As = 188·2·3 = 1128 mm² (lo que suma AsT_*_Col).
        Dim s = Seccion("D-188", 2)
        Dim l = MuroService.BarrasMalla(s)
        Assert.AreEqual(188.0F * 2 * 3.0F, l.Sum(Function(b) b.Asb), 0.5F)
        Assert.AreEqual(2, l.Select(Function(b) b.Coordenada_X).Distinct().Count(), "dos caras")
        Assert.IsTrue(l.All(Function(b) Math.Abs(b.Coordenada_Y) <= 1.5F))
    End Sub

    <TestMethod>
    Public Sub BarrasMalla_UnaCapaVaEnElEje()
        Dim l = MuroService.BarrasMalla(Seccion("D-084", 1))
        Assert.IsTrue(l.Count > 0)
        Assert.IsTrue(l.All(Function(b) b.Coordenada_X = 0))
        Assert.AreEqual(84.0F * 3.0F, l.Sum(Function(b) b.Asb), 0.5F)
    End Sub

    <TestMethod>
    Public Sub SinMalla_NoAgregaNada()
        Assert.AreEqual(0, MuroService.BarrasMalla(Seccion("None", 0)).Count)
        Assert.AreEqual(0, MuroService.BarrasMalla(Seccion("D-188", 0)).Count, "0 capas")
    End Sub

    <TestMethod>
    Public Sub MuroSoloConMalla_TieneDiagrama()
        ' Antes: sin barras no había diagrama y el C/D quedaba en 100 ("cumple").
        Dim s = Seccion("D-188", 2)
        Assert.AreEqual(0, s.ListaRefuerzoCompleto_Top.Count)
        MuroService.ActualizarDiagramaYFactor(s, Nothing)
        Assert.IsTrue(s.Lista_Mn_Top.Count > 2, "hay diagrama Top")
        Assert.IsTrue(s.Lista_Mn_Bot.Count > 2, "hay diagrama Bot")
        Assert.IsTrue(s.Lista_Mn_Top.Max() > 0)
    End Sub

    <TestMethod>
    Public Sub LaMallaAumentaLaCapacidad()
        Dim s = Seccion("D-188", 2)
        Dim barras As New System.Collections.Generic.List(Of RefuerzoSimple)
        For Each y In {-1.45F, -1.35F, 1.35F, 1.45F}
            barras.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, -0.05F, y))
            barras.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, 0.05F, y))
        Next
        s.ListaRefuerzoCompleto_Top = barras
        s.ListaRefuerzoCompleto_Bot = barras.ToList()
        Dim conMalla = Funcion_Diagrama_Interaccion(0.15F, 3.0F, MuroService.RefuerzoParaDI(s, True), 28, 420, 200000, 0)
        Dim sinMalla = Funcion_Diagrama_Interaccion(0.15F, 3.0F, barras, 28, 420, 200000, 0)
        Assert.IsTrue(conMalla.Item1.Max() > sinMalla.Item1.Max(), "φMn máx con malla > sin malla")
        Assert.AreEqual(barras.Count, s.ListaRefuerzoCompleto_Top.Count, "la lista guardada no se toca")
    End Sub

    <TestMethod>
    Public Sub Malla_LlevaFy490_YBarrasSigueEn420()
        Dim l = MuroService.BarrasMalla(Seccion("D-188", 2))
        Assert.IsTrue(l.All(Function(b) b.Fy = 490.0F))
        Dim barra As New RefuerzoSimple(1, "#5", 15.9F, 199.7F, 0, 0)
        Assert.AreEqual(420.0F, barra.FyEfectivo(MuroService.FY_DIAGRAMA_MUROS), "barra sin fy propio = el general")
    End Sub

    <TestMethod>
    Public Sub Motor_RespetaFyPorBarra()
        ' Todas las barras con Fy = 490 propio ≡ fy general 490.
        Dim mk = Function(fyPropio As Single)
                     Dim l As New System.Collections.Generic.List(Of RefuerzoSimple)
                     For Each y In {-1.4F, -0.5F, 0.5F, 1.4F}
                         l.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, 0, y) With {.Fy = fyPropio})
                     Next
                     Return l
                 End Function
        Dim propio = Funcion_Diagrama_Interaccion(0.15F, 3.0F, mk(490), 28, 420, 200000, 0)
        Dim general = Funcion_Diagrama_Interaccion(0.15F, 3.0F, mk(0), 28, 490, 200000, 0)
        Assert.AreEqual(general.Item4(0), propio.Item4(0), 1.0F, "Pn,max")
        Assert.AreEqual(general.Item4.Last(), propio.Item4.Last(), 1.0F, "Pmin = −Σfy·As")
        Assert.AreEqual(general.Item1.Max(), propio.Item1.Max(), general.Item1.Max() * 0.001F, "φMn máx")
        ' Y con 420 da menos que con 490
        Dim con420 = Funcion_Diagrama_Interaccion(0.15F, 3.0F, mk(0), 28, 420, 200000, 0)
        Assert.IsTrue(propio.Item1.Max() > con420.Item1.Max())
    End Sub

    <TestMethod>
    Public Sub MuroSoloConMalla_TraccionPuraUsa490()
        Dim s = Seccion("D-188", 2)
        MuroService.ActualizarDiagramaYFactor(s, Nothing)
        Dim asMalla = 188.0F * 2 * 3.0F
        Assert.AreEqual(-0.9F * 490.0F * asMalla / 1000, s.Lista_Pn_Top.Last(), 1.0F, "φPmin = −0.9·490·As")
    End Sub

    <TestMethod>
    Public Sub CapasVerticales_Respaldos()
        Assert.AreEqual(2, MuroService.CapasVerticales(2, 0, 8), "manda el horizontal")
        Assert.AreEqual(1, MuroService.CapasVerticales(1, 2, 8))
        Assert.AreEqual(2, MuroService.CapasVerticales(0, 2, 8), "horizontal en 0 → malla")
        Assert.AreEqual(2, MuroService.CapasVerticales(0, 0, 8), "sin nada, par → 2")
        Assert.AreEqual(1, MuroService.CapasVerticales(0, 0, 7), "impar → 1")
        Assert.AreEqual(1, MuroService.CapasVerticales(0, 0, 0))
    End Sub

End Class
