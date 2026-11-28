Imports System.Linq
Imports ClosedXML.Excel
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>Excel de Resultados de muros con ClosedXML: factor definitivo, LV contra LV, sección de base por cota.</summary>
<TestClass>
Public Class MurosResultadosExcelServiceTests

    Private Shared Function Sec(piso As String, z As Single, altura As Single,
                                rhoCol As Single, rhoReq As Single, di As Single) As SeccionMuro
        Dim s As New SeccionMuro With {.Piso = piso, .Coor_Z_Bot = z, .Coor_Z_Top = z + altura, .Altura = altura,
                                       .Lw_Planos = 4, .tw_Planos = 0.25F,
                                       .Cuantia_Top_Col = rhoCol, .Cuantia_Bot_Col = rhoCol,
                                       .Cuantia_Top_Req = rhoReq, .Cuantia_Bot_Req = rhoReq,
                                       .Factor_Demanda_Flexo_Top = di, .Factor_Demanda_Flexo_Bot = di,
                                       .AsH_Col = 500, .AsH_Req_Top = 400, .F_Cortante = 1.3F}
        Return s
    End Function

    Private Shared Function Proyecto() As List(Of Muro)
        Dim m As New Muro With {.Name = "P1", .Label = "MW1", .Lw = 4, .tw = 0.25F, .Ref_Modificado_Muros = True}
        ' Base en z = 0 pero con el piso MÁS ALTO (4.5 m): antes se tomaba la de menor Altura.
        Dim base = Sec("S1", 0, 4.5F, 0.5F, 0.6F, 1.2F)        ' ρ 0.83 no cumple, DI 1.2 cumple → definitivo 1.2
        base.EB_I_Bot.L_EB_Req = 0.6F : base.EB_I_Bot.L_EB = 0.6F
        base.EB_I_Bot.RefH_Req = 1 : base.EB_I_Bot.RefH.Acero_T = 1.1F
        m.Lista_Secciones.Add(base)
        m.Lista_Secciones.Add(Sec("P2", 4.5F, 2.8F, 0.4F, 0.3F, 0.8F))   ' ρ 1.33 cumple, DI 0.8 no → definitivo 1.33
        m.Lista_Secciones.Add(Sec("P3", 7.3F, 2.8F, 0.3F, 0.4F, 0.7F))   ' ninguno cumple → el mayor: 0.75
        ' LH cumple pero LV no (antes el "Chequeo LV" miraba el LH).
        m.LV_EB_I_Col_Esp = 2 : m.LV_EB_I_Req_Def = 5
        Dim sinRefuerzo As New Muro With {.Name = "P9", .Label = "MW9"}
        sinRefuerzo.Lista_Secciones.Add(Sec("S1", 0, 3, 0, 0.5F, 0))
        Return New List(Of Muro) From {m, sinRefuerzo}
    End Function

    <TestMethod>
    Public Sub Resumen_UsaElFactorDefinitivoYSoloMurosCalculados()
        Using wb = MurosResultadosExcelService.ResumenPorMuro(Proyecto())
            Dim ws = wb.Worksheet(1)
            Assert.AreEqual("MW1", ws.Cell(3, 2).GetString())
            Assert.IsTrue(ws.Cell(4, 1).IsEmpty(), "el muro sin refuerzo no se exporta")
            Assert.AreEqual("P3 (Top)", ws.Cell(3, 5).GetString(), "gobierna el menor factor definitivo")
            Assert.AreEqual(0.75, ws.Cell(3, 10).GetDouble(), 0.001)
            Assert.AreEqual(0.7, ws.Cell(3, 9).GetDouble(), 0.001, "C/D del diagrama a la vista")
        End Using
    End Sub

    <TestMethod>
    Public Sub Resumen_LVSeRevisaContraLVYLaBaseEsLaDeMenorCota()
        Using wb = MurosResultadosExcelService.ResumenPorMuro(Proyecto())
            Dim ws = wb.Worksheet(1)
            Assert.AreEqual(1.0, ws.Cell(3, 19).GetDouble(), 0.001, "LH col/req de la base (S1)")
            Assert.AreEqual(0.4, ws.Cell(3, 22).GetDouble(), 0.001, "LV col/req = 2/5")
            Assert.AreEqual(1.1, ws.Cell(3, 25).GetDouble(), 0.001, "Ash de la base")
        End Using
    End Sub

    <TestMethod>
    Public Sub Completo_UnaFilaPorSeccionConDefinitivo()
        Using wb = MurosResultadosExcelService.CompletoPorSeccion(Proyecto())
            Dim ws = wb.Worksheet(1)
            CollectionAssert.AreEqual({"S1", "P2", "P3"}, {ws.Cell(3, 3).GetString(), ws.Cell(4, 3).GetString(), ws.Cell(5, 3).GetString()})
            Assert.AreEqual(1.2, ws.Cell(3, 10).GetDouble(), 0.001, "S1: ρ no cumple, DI sí → el que cumple")
            Assert.AreEqual(1.33, ws.Cell(4, 10).GetDouble(), 0.001)
            Assert.IsTrue(ws.Cell(6, 1).IsEmpty())
        End Using
    End Sub

    <TestMethod>
    Public Sub SinRequeridoSaleGuionNoCero()
        Dim m As New Muro With {.Name = "A", .Label = "A", .Ref_Modificado_Muros = True}
        m.Lista_Secciones.Add(New SeccionMuro With {.Piso = "P1", .Lw_Planos = 3, .tw_Planos = 0.2F})
        Using wb = MurosResultadosExcelService.ResumenPorMuro({m})
            Assert.AreEqual("-", wb.Worksheet(1).Cell(3, 10).GetString())
            Assert.AreEqual("-", wb.Worksheet(1).Cell(3, 19).GetString())
        End Using
    End Sub

End Class
