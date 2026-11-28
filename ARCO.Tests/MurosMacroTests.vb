Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Macroparámetros del módulo de muros (MurosMacroService). Fija las
''' correcciones del 2026-11-27: pisos reales en vez de Info.NPisos (que nunca
''' se asignaba salvo un "= 20" olvidado), cortante sísmico desde la fase
''' "Sísmicas" en vez de un nombre adivinado, y sin reventar con pocos muros.
''' </summary>
<TestClass>
Public Class MurosMacroTests

    Private Shared Function MuroCon(nombre As String, ParamArray pisos() As String) As Muro
        Dim m As New Muro With {.Name = nombre, .Label = nombre, .Lista_Secciones = New List(Of SeccionMuro)}
        For Each p In pisos
            m.Lista_Secciones.Add(New SeccionMuro With {.Name = nombre, .Piso = p})
        Next
        Return m
    End Function

    <TestMethod>
    Public Sub NumeroPisos_CuentaPisosDistintosConMuros()
        Dim muros = New List(Of Muro) From {
            MuroCon("M1", "P1", "P2", "P3"),
            MuroCon("M2", "P1", "P2"),
            MuroCon("M3", "p3", "P4")        ' mayúsculas no duplican
        }
        Assert.AreEqual(4, MurosMacroService.NumeroPisos(muros))
        Assert.AreEqual(0, MurosMacroService.NumeroPisos(Nothing))
    End Sub

    <TestMethod>
    Public Sub CombinacionesSismo_UsaLaFaseSismicaPorDireccion()
        Dim m As New cMuros()
        m.ListA_Combinaciones_Sismo.AddRange({"SismoX (e=0.00)", "SismoY (e=0.00)", "(0) OrtX (e=0.00)"})
        CollectionAssert.AreEquivalent({"SismoX (e=0.00)", "(0) OrtX (e=0.00)"},
                                       MurosMacroService.CombinacionesSismo(m, eDireccion.X).ToArray())
        CollectionAssert.AreEqual({"SismoY (e=0.00)"},
                                  MurosMacroService.CombinacionesSismo(m, eDireccion.Y).ToArray())
    End Sub

    <TestMethod>
    Public Sub CombinacionesSismo_SinFaseSismica_CaeALasDeDiseno()
        ' Convención de la empresa: con el nombre adivinado de antes ninguna
        ' de estas coincidía y .Max() reventaba.
        Dim m As New cMuros()
        m.ListA_Combinaciones_Design.AddRange({"(20_d) 1.4CM", "(27_d) 1.2CM+1.0OrtX+1.0CV+1.6H", "(28_d) 1.2CM+1.0OrtY+1.0CV+1.6H"})
        CollectionAssert.AreEqual({"(27_d) 1.2CM+1.0OrtX+1.0CV+1.6H"},
                                  MurosMacroService.CombinacionesSismo(m, eDireccion.X).ToArray())
    End Sub

    <TestMethod>
    Public Sub VmaxSeccion_MaximoAbsoluto_Y_CeroSinCombinaciones()
        Dim s As New SeccionMuro With {.Piso = "P1"}
        s.Lista_Combinaciones.Add(New SeccionMuro.Fuerzas_Elementos With {.Name = "A", .V2 = -800})
        s.Lista_Combinaciones.Add(New SeccionMuro.Fuerzas_Elementos With {.Name = "B", .V2 = 500})
        s.Lista_Combinaciones.Add(New SeccionMuro.Fuerzas_Elementos With {.Name = "C", .V2 = 2000})
        Assert.AreEqual(800.0F, MurosMacroService.VmaxSeccion(s, {"A", "B"}))
        Assert.AreEqual(0.0F, MurosMacroService.VmaxSeccion(s, New String() {}), "sin combinaciones no revienta")
    End Sub

    <TestMethod>
    Public Sub Fraccion_TotalCero_EsCero()
        Assert.AreEqual(0.25F, MurosMacroService.Fraccion(1, 4))
        Assert.AreEqual(0.0F, MurosMacroService.Fraccion(1, 0))
        Assert.AreEqual(0.0F, MurosMacroService.Fraccion(1, Single.NaN))
    End Sub

    Private Shared Function ConPorc(nombre As String, porc As Single) As Muro
        Return New Muro With {.Name = nombre, .Porc_Vs = porc}
    End Function

    <TestMethod>
    Public Sub Protagonicos_ReglaDel75PorCiento()
        ' 0.30, 0.25 (siempre protagónicos), 0.20 (0.20/0.25 = 0.80 > 0.75 → P),
        ' 0.10 (0.10/0.20 = 0.50 → corte), 0.09 (después del corte → C).
        Dim l = New List(Of Muro) From {ConPorc("A", 0.3F), ConPorc("B", 0.25F), ConPorc("C", 0.2F), ConPorc("D", 0.1F), ConPorc("E", 0.09F)}
        MurosMacroService.ClasificarProtagonicos(l)
        CollectionAssert.AreEqual({eTipoMuro.Protagonico, eTipoMuro.Protagonico, eTipoMuro.Protagonico, eTipoMuro.Complemento, eTipoMuro.Complemento},
                                  l.Select(Function(m) m.TipoMuro).ToArray())
    End Sub

    <TestMethod>
    Public Sub Protagonicos_UnSoloMuroONinguno_NoRevienta()
        Dim uno = New List(Of Muro) From {ConPorc("A", 1.0F)}
        MurosMacroService.ClasificarProtagonicos(uno)
        Assert.AreEqual(eTipoMuro.Protagonico, uno(0).TipoMuro)
        MurosMacroService.ClasificarProtagonicos(New List(Of Muro))
        MurosMacroService.ClasificarProtagonicos(Nothing)
    End Sub

    <TestMethod>
    Public Sub AlturaYEsbeltez_HwEsAlturaReal_NoCotaSuperior()
        ' Base en z = -6 (sótanos), cubierta en z = 30: altura 36, no 30.
        Dim m As New Muro With {.Name = "M1", .Lw = 6, .Hw = 30,
                                .Lista_Secciones = New List(Of SeccionMuro) From {
                                    New SeccionMuro With {.Piso = "S1", .Coor_Z_Bot = -6, .Coor_Z_Top = 0},
                                    New SeccionMuro With {.Piso = "P1", .Coor_Z_Bot = 0, .Coor_Z_Top = 30}}}
        MurosMacroService.ActualizarAlturaYEsbeltez(m)
        Assert.AreEqual(36.0F, m.Hw, 0.001F)
        Assert.AreEqual(6.0F, m.Ar, 0.001F)

        ' Base en z = +3: antes Hw = 33 (cota), ahora 30 → c_lim deja de ser no conservador.
        Dim m2 As New Muro With {.Name = "M2", .Lw = 5,
                                 .Lista_Secciones = New List(Of SeccionMuro) From {
                                     New SeccionMuro With {.Piso = "P1", .Coor_Z_Bot = 3, .Coor_Z_Top = 33}}}
        MurosMacroService.ActualizarAlturaYEsbeltez(m2)
        Assert.AreEqual(30.0F, m2.Hw, 0.001F)
    End Sub

    <TestMethod>
    Public Sub AlturaYEsbeltez_SinCotas_ConservaHw_YLwCeroNoDivide()
        Dim m As New Muro With {.Name = "M1", .Lw = 0, .Hw = 12, .Lista_Secciones = New List(Of SeccionMuro)}
        MurosMacroService.ActualizarAlturaYEsbeltez(m)
        Assert.AreEqual(12.0F, m.Hw)
        Assert.AreEqual(0.0F, m.Ar)
    End Sub

    <TestMethod>
    Public Sub Protagonicos_PorcentajesEnCero_NoDividePorCero()
        Dim l = New List(Of Muro) From {ConPorc("A", 0), ConPorc("B", 0), ConPorc("C", 0)}
        MurosMacroService.ClasificarProtagonicos(l)
        Assert.AreEqual(eTipoMuro.Complemento, l(2).TipoMuro)
    End Sub

End Class
