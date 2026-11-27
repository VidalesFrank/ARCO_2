Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Collections.Generic
Imports ARCO

''' <summary>
''' Factor definitivo de flexo-compresión de muros (decisión del 2026-11-27).
''' Dos lecturas por extremo: relación de cuantías ρcol/ρreq y C/D del diagrama
''' de interacción. Regla con UMBRAL_CD = 0.90:
'''   ambos cumplen → el menor · uno cumple → ese · ninguno → el mayor.
''' Antes Resultados y el reporte por sección decidían con ρ, y Resumen, planta
''' y dashboard con el DI: el mismo piso salía con veredictos distintos.
''' </summary>
<TestClass>
Public Class MuroFlexoDefinitivoTests

    Private Shared Function Def(fc As Double, fdi As Double) As Double
        Return MurosResumenService.FactorFlexoDefinitivo(fc, fdi)
    End Function

    <TestMethod>
    Public Sub AmbosCumplen_TomaElMenor()
        Assert.AreEqual(1.1, Def(1.1, 1.6), 0.000001)
        Assert.AreEqual(0.95, Def(1.4, 0.95), 0.000001)
    End Sub

    <TestMethod>
    Public Sub SoloUnoCumple_TomaElQueCumple()
        Assert.AreEqual(1.2, Def(1.2, 0.7), 0.000001, "cuantía cumple, DI no")
        Assert.AreEqual(1.05, Def(0.6, 1.05), 0.000001, "DI cumple, cuantía no")
    End Sub

    <TestMethod>
    Public Sub NingunoCumple_TomaElMayor()
        Assert.AreEqual(0.85, Def(0.85, 0.5), 0.000001)
        Assert.AreEqual(0.8, Def(0.3, 0.8), 0.000001)
    End Sub

    <TestMethod>
    Public Sub Umbral_SeEvaluaConLoQueSeImprime()
        ' 0.8999 se imprime 0.90 → cuenta como cumple → con el otro cumpliendo, el menor.
        Assert.AreEqual(0.8999, Def(0.8999, 1.5), 0.000001)
        ' 0.894 se imprime 0.89 → no cumple → manda el que cumple.
        Assert.AreEqual(1.5, Def(0.894, 1.5), 0.000001)
    End Sub

    <TestMethod>
    Public Sub SinDato_UsaElOtro_YSinNingunoEsNaN()
        Assert.AreEqual(0.7, Def(Double.NaN, 0.7), 0.000001)
        Assert.AreEqual(1.3, Def(1.3, Double.NaN), 0.000001)
        Assert.IsTrue(Double.IsNaN(Def(Double.NaN, Double.NaN)))
        Assert.AreEqual(1.3, Def(1.3, Double.PositiveInfinity), 0.000001)
    End Sub

    <TestMethod>
    Public Sub FactorDI_CeroOCentinela100_EsSinCalculo()
        Assert.IsTrue(Double.IsNaN(MurosResumenService.FactorDI(0)))
        Assert.IsTrue(Double.IsNaN(MurosResumenService.FactorDI(100)))
        Assert.AreEqual(1.25, MurosResumenService.FactorDI(1.25F), 0.0001)
    End Sub

    Private Shared Function Sec(colT As Single, reqT As Single, diT As Single,
                                colB As Single, reqB As Single, diB As Single) As SeccionMuro
        Return New SeccionMuro With {
            .Piso = "P1",
            .Cuantia_Top_Col = colT, .Cuantia_Top_Req = reqT, .Factor_Demanda_Flexo_Top = diT,
            .Cuantia_Bot_Col = colB, .Cuantia_Bot_Req = reqB, .Factor_Demanda_Flexo_Bot = diB,
            .F_Cortante = 1.5F,
            .Chequeo_EB_I_Top_Esf = "No requiere", .Chequeo_EB_I_Bot_Esf = "No requiere",
            .Chequeo_EB_D_Top_Esf = "No requiere", .Chequeo_EB_D_Bot_Esf = "No requiere",
            .Chequeo_EB_I_Top_Def = "No requiere", .Chequeo_EB_I_Bot_Def = "No requiere",
            .Chequeo_EB_D_Top_Def = "No requiere", .Chequeo_EB_D_Bot_Def = "No requiere"
        }
    End Function

    <TestMethod>
    Public Sub Seccion_ElPeorExtremoGobierna()
        ' Top: ρ 1.5 / DI 1.2 → 1.2.  Bot: ρ 0.6 / DI 1.1 → 1.1 (el que cumple).
        Dim s = Sec(0.6F, 0.4F, 1.2F, 0.3F, 0.5F, 1.1F)
        Assert.AreEqual(1.2, MurosResumenService.FlexoExtremo(s, True).FDef, 0.0001)
        Assert.AreEqual(1.1, MurosResumenService.FlexoExtremo(s, False).FDef, 0.0001)
        Assert.AreEqual(1.1, MurosResumenService.FlexoDefinitivoSeccion(s), 0.0001)
    End Sub

    <TestMethod>
    Public Sub Estado_SaleDelDefinitivo_NoDeLaCuantiaSola()
        ' ρ no cumple (0.6) pero el DI sí (1.1): antes el reporte por sección
        ' decía "Revisar"; con el definitivo cumple.
        Dim s = Sec(0.3F, 0.5F, 1.1F, 0.3F, 0.5F, 1.1F)
        Dim m As New Muro With {.Label = "M1", .Lista_Secciones = New List(Of SeccionMuro) From {s}}
        Dim f = MurosResumenService.CalcularFilaSeccion(m, s)
        Assert.AreEqual(EstadoChequeoMuro.OK, f.EstadoFlexion)
        Assert.AreEqual(1.1, f.FFlexDef, 0.0001)
    End Sub

    <TestMethod>
    Public Sub Estado_AmbosFallan_Revisar()
        Dim s = Sec(0.3F, 0.5F, 0.7F, 0.3F, 0.5F, 0.7F)
        Dim m As New Muro With {.Label = "M1", .Lista_Secciones = New List(Of SeccionMuro) From {s}}
        Assert.AreEqual(EstadoChequeoMuro.Revisar, MurosResumenService.CalcularFilaSeccion(m, s).EstadoFlexion)
    End Sub

    <TestMethod>
    Public Sub FilaMuro_UsaElDefinitivo()
        ' DI no cumple (0.7) pero ρ sí (1.5): antes el Resumen por muro (que
        ' miraba solo el DI) decía 0.70; ahora 1.50.
        Dim s = Sec(0.75F, 0.5F, 0.7F, 0.75F, 0.5F, 0.7F)
        Dim m As New Muro With {.Label = "M1", .Lista_Secciones = New List(Of SeccionMuro) From {s}}
        Dim f = MurosResumenService.CalcularFila(m)
        Assert.AreEqual(1.5F, f.FFlexMin, 0.0001F)
    End Sub

    ' ── Diagrama de interacción con P con signo ──────────────────────────

    Private Shared Function Fuerza(pArco As Single, m As Single) As SeccionMuro.Fuerzas_Elementos
        Return New SeccionMuro.Fuerzas_Elementos With {
            .Name = "C", .P = Math.Abs(pArco), .M3 = Math.Abs(m),
            .P_Top = pArco, .P_Bot = pArco, .M3_Top = m, .M3_Bot = m,
            .TieneFuerzasConSigno = True, .P_ConSigno = True
        }
    End Function

    <TestMethod>
    Public Sub DemandaPM_TraccionEntraNegativa()
        Dim d = MuroService.DemandaPM(Fuerza(-1200, -800), esTop:=True)
        Assert.AreEqual(-1200.0F, d.Pu)
        Assert.AreEqual(800.0F, d.Mu)
    End Sub

    <TestMethod>
    Public Sub DI_TraccionDaMenorCDQueLaMismaCompresion()
        ' Diagrama simple (M, P): por debajo del balanceado la compresión
        ' aumenta φMn, así que evaluar la tracción como compresión sobreestima
        ' la capacidad (lo que pasaba con |P|).
        Dim mn As New List(Of Single) From {0, 1500, 2500, 1500, 0}
        Dim pn As New List(Of Single) From {8000, 5000, 2000, -500, -2000}
        Dim cdTrac = MuroService.CalculoFactorCapacidad(
            New List(Of SeccionMuro.Fuerzas_Elementos) From {Fuerza(-1000, 1000)}, mn, pn, esTop:=True).Item2
        Dim cdComp = MuroService.CalculoFactorCapacidad(
            New List(Of SeccionMuro.Fuerzas_Elementos) From {Fuerza(1000, 1000)}, mn, pn, esTop:=True).Item2
        Assert.IsTrue(cdTrac < cdComp, $"C/D tracción {cdTrac} vs compresión {cdComp}")
    End Sub

End Class
