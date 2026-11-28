Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Ficha del edificio y mapa ALR–cortante del dashboard de muros
''' (MurosFichaService).
''' </summary>
<TestClass>
Public Class MurosFichaTests

    ' Muro con dos secciones (base en z0). Base: Lw × tw, f'c, Vu.
    Private Shared Function MuroDe(nombre As String, dir As eDireccion, lw As Single, tw As Single,
                                   fc As Single, vu As Single, alrD As Single,
                                   Optional z0 As Single = 0, Optional h As Single = 6,
                                   Optional protagonico As Boolean = False) As Muro
        Dim m As New Muro With {.Name = nombre, .Label = nombre, .Direccion = dir, .ALR_D = alrD,
                                .TipoMuro = If(protagonico, eTipoMuro.Protagonico, eTipoMuro.Complemento),
                                .Lista_Secciones = New List(Of SeccionMuro)}
        m.Lista_Secciones.Add(New SeccionMuro With {.Piso = "P2", .Coor_Z_Bot = z0 + h / 2, .Coor_Z_Top = z0 + h,
                                                    .Lw_Planos = lw, .tw_Planos = tw, .fc = fc, .Vu = vu / 2})
        m.Lista_Secciones.Add(New SeccionMuro With {.Piso = "P1", .Coor_Z_Bot = z0, .Coor_Z_Top = z0 + h / 2,
                                                    .Lw_Planos = lw, .tw_Planos = tw, .fc = fc, .Vu = vu})
        Return m
    End Function

    <TestMethod>
    Public Sub CortanteNormalizado_EnMPaRaiz()
        ' Vu = 1200 kN, Acv = 4.0 × 0.25 = 1.0 m² → 1.2 MPa; √28 = 5.2915 → 0.2268
        Assert.AreEqual(0.2268, MurosFichaService.CortanteNormalizado(1200, 4.0, 0.25, 28), 0.0005)
        Assert.IsTrue(Double.IsNaN(MurosFichaService.CortanteNormalizado(1200, 0, 0.25, 28)))
        Assert.IsTrue(Double.IsNaN(MurosFichaService.CortanteNormalizado(0, 4.0, 0.25, 28)))
    End Sub

    <TestMethod>
    Public Sub Esbeltez_LimitesDeNSR10()
        Assert.AreEqual(MurosFichaService.eEsbeltez.Bajo, MurosFichaService.ClasificarEsbeltez(1.5))
        Assert.AreEqual(MurosFichaService.eEsbeltez.Intermedio, MurosFichaService.ClasificarEsbeltez(1.8))
        Assert.AreEqual(MurosFichaService.eEsbeltez.Esbelto, MurosFichaService.ClasificarEsbeltez(2.0))
    End Sub

    <TestMethod>
    Public Sub Altura_EsDiferenciaDeCotas_NoLaCotaSuperior()
        ' Base en z = -6 (sótanos): la cota superior es 30, la altura 36.
        Dim m = MuroDe("M1", eDireccion.X, 4, 0.25F, 28, 1000, 0.1F, z0:=-6, h:=36)
        Assert.AreEqual(36.0, MurosFichaService.AlturaMuro(m), 0.001)
    End Sub

    <TestMethod>
    Public Sub Mapa_UsaLaSeccionDeBase_YOmiteSinDato()
        Dim conDato = MuroDe("M1", eDireccion.X, 4, 0.25F, 28, 1200, 0.25F, h:=12)
        Dim sinALR = MuroDe("M2", eDireccion.Y, 4, 0.25F, 28, 1200, 0)
        Dim pts = MurosFichaService.PuntosMapa({conDato, sinALR})
        Assert.AreEqual(1, pts.Count, "un muro sin ALR no entra al mapa")
        Dim p = pts.Single()
        Assert.AreEqual(0.25, p.ALR, 0.0001)
        Assert.AreEqual(0.2268, p.VNorm, 0.0005, "Vu de la base (1200), no del piso alto (600)")
        Assert.AreEqual(3.0, p.HwLw, 0.001)
        Assert.AreEqual(MurosFichaService.eEsbeltez.Esbelto, p.Esbeltez)
    End Sub

    <TestMethod>
    Public Sub Mapa_SinALRDinamico_UsaElGravitacional()
        Dim m = MuroDe("M1", eDireccion.X, 4, 0.25F, 28, 1200, 0)
        m.ALR_G = 0.12F
        Assert.AreEqual(0.12, MurosFichaService.ALRMapa(m), 0.0001)
    End Sub

    <TestMethod>
    Public Sub Ficha_IndicadoresPorDireccion()
        Dim ms As New cMuros()
        ms.Lista_Muros.Add(MuroDe("MX1", eDireccion.X, 6, 0.3F, 28, 2000, 0.3F, protagonico:=True))
        ms.Lista_Muros.Add(MuroDe("MX2", eDireccion.X, 3, 0.2F, 21, 400, 0.1F))
        ms.Lista_Muros.Add(MuroDe("MY1", eDireccion.Y, 5, 0.25F, 28, 900, 0.4F, protagonico:=True))
        ms.Lista_Muros(0).Porc_Vs = 0.7F
        ms.Lista_Muros(1).Porc_Vs = 0.3F
        ms.Lista_Muros(2).Porc_Vs = 1.0F
        ms.Densidad_X = 0.024F : ms.IM_X = 0.012F

        Dim f = MurosFichaService.CalcularFicha(ms)
        Assert.AreEqual(3, f.NMuros)
        Assert.AreEqual(2, f.NPisos)
        Assert.AreEqual(6.0, f.AlturaMax, 0.001)
        Assert.AreEqual(21.0, f.FcMin) : Assert.AreEqual(28.0, f.FcMax)
        Assert.AreEqual(2, f.X.NMuros) : Assert.AreEqual(1, f.X.NProtagonicos)
        Assert.AreEqual(0.7, f.X.PctVProtagonicos, 0.0001)
        Assert.AreEqual(0.3, f.X.ALRMax, 0.0001) : Assert.AreEqual(0.2, f.X.ALRProm, 0.0001)
        Assert.AreEqual(0.024, f.X.Densidad, 0.00001)
        Assert.AreEqual(0.4, f.Y.ALRMax, 0.0001)
    End Sub

    <TestMethod>
    Public Sub Ficha_SinMuros_NoRevienta()
        Dim f = MurosFichaService.CalcularFicha(New cMuros())
        Assert.AreEqual(0, f.NMuros)
        Assert.IsTrue(Double.IsNaN(f.X.ALRMax))
        Dim f2 = MurosFichaService.CalcularFicha(Nothing)
        Assert.AreEqual(0, f2.NMuros)
    End Sub

End Class
