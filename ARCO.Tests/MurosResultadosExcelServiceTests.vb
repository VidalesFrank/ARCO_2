Imports System.Linq
Imports System.Windows.Forms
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

    ' ── LV por demanda (Opt_LV_Reporte_Demanda) ──────────────────────────

    Private Shared Function MuroLv(mu As Single, vu As Single) As Muro
        Dim m = Proyecto()(0)
        m.Hw = 30
        m.Lista_Secciones(0).Mu_Gob_Bot = mu : m.Lista_Secciones(0).Vu_Gob_Bot = vu
        Return m
    End Function

    <TestMethod>
    Public Sub LvPorDemanda_MaximoEntreLwYMuSobre4Vu_ConCotas()
        Assert.AreEqual(6.0F, MuroCService.LvPorDemanda(MuroLv(24000, 1000)), 0.001F, "Mu/4Vu")
        Assert.AreEqual(4.0F, MuroCService.LvPorDemanda(MuroLv(8000, 1000)), 0.001F, "gobierna Lw")
        Assert.AreEqual(4.0F, MuroCService.LvPorDemanda(MuroLv(24000, 0.5F)), 0.001F, "Vu despreciable → Lw")
        Assert.AreEqual(30.0F, MuroCService.LvPorDemanda(MuroLv(240000, 1000)), 0.001F, "tope Hw")
    End Sub

    <TestMethod>
    Public Sub Resumen_LvPorDemandaReemplazaLaSumaDePisos()
        Dim m = MuroLv(24000, 1000)          ' Mu/4Vu = 6
        m.LV_EB_I_Req_Def = 15 : m.LV_EB_I_Req_Esf = 20 : m.LV_EB_I_Col_Esp = 6
        Using wb = MurosResultadosExcelService.ResumenPorMuro({m})
            Assert.AreEqual(20.0, wb.Worksheet(1).Cell(3, 20).GetDouble(), 0.001, "por defecto, como siempre")
            Assert.AreEqual("LV req (m)", wb.Worksheet(1).Cell(2, 20).GetString())
            Assert.IsTrue(wb.Worksheet(1).Cell(5, 1).IsEmpty())
        End Using
        Using wb = MurosResultadosExcelService.ResumenPorMuro({m}, lvPorDemanda:=True)
            Dim ws = wb.Worksheet(1)
            Assert.AreEqual(6.0, ws.Cell(3, 20).GetDouble(), 0.001)
            Assert.AreEqual(1.0, ws.Cell(3, 22).GetDouble(), 0.001, "LV col/req con el LV por demanda")
            StringAssert.Contains(ws.Cell(2, 20).GetString(), "Mu/4Vu")
            Assert.AreEqual(MuroCService.NOTA_LV_DEMANDA, ws.Cell(5, 1).GetString())
        End Using
        Assert.AreEqual(15.0F, m.LV_EB_I_Req_Def, "el reporte no modifica el muro")
    End Sub

    <TestMethod>
    Public Sub LvPorDemanda_SinRequerirPorDeformacionesNoReporta()
        Dim m = MuroLv(24000, 1000)
        m.LV_EB_I_Req_Def = 0 : m.LV_EB_I_Req_Esf = 9
        Assert.AreEqual(0.0F, MuroCService.LvRequerido(m, True, porDemanda:=True))
        Assert.AreEqual(9.0F, MuroCService.LvRequerido(m, True, porDemanda:=False))
    End Sub

    <TestMethod>
    Public Sub LvReportePorDemanda_SoloConMetodoPorDeformaciones()
        Dim cm As New cMuros With {.Opt_Validado_Usuario = True, .Opt_LV_Reporte_Demanda = True,
                                   .Opt_Metodo_EB = cMuros.eMetodoEB.Ambos}
        Assert.IsFalse(cm.LvReportePorDemanda())
        cm.Opt_Metodo_EB = cMuros.eMetodoEB.Deformaciones
        Assert.IsTrue(cm.LvReportePorDemanda())
    End Sub

    <TestMethod>
    Public Sub CumpleLv_UsaElUmbralUnico()
        Dim m = MuroLv(24000, 1000)          ' por demanda: 6 m
        m.LV_EB_I_Req_Def = 15 : m.LV_EB_I_Col_Esp = 5.5F
        Assert.IsFalse(MuroCService.CumpleLv(m, True, porDemanda:=False), "5.5/15")
        Assert.IsTrue(MuroCService.CumpleLv(m, True, porDemanda:=True), "5.5/6 = 0.92")
        m.LV_EB_I_Col_Esp = 5
        Assert.IsFalse(MuroCService.CumpleLv(m, True, porDemanda:=True), "5/6 = 0.83")
        Assert.IsTrue(MuroCService.CumpleLv(m, False, porDemanda:=True), "el derecho no requiere")
    End Sub

    ' Con la opción activa, pantalla, Excel, auditoría y .docx dan el mismo LV y veredicto.
    <TestMethod>
    Public Sub LvPorDemanda_ConsistenteEnTodasLasSalidas()
        Dim p = Form_00_PaginaPrincipal.proyecto
        Dim cm = p.Elementos.Muros
        Dim m = MuroLv(24000, 1000) : m.Name = "LVX" : m.Label = "LVX"
        m.LV_EB_I_Req_Def = 15 : m.LV_EB_I_Req_Esf = 20 : m.LV_EB_I_Col_Esp = 6      ' demanda 6/6 cumple; suma no
        m.LV_EB_D_Req_Def = 15 : m.LV_EB_D_Col_Esp = 3                               ' 3/6 no cumple
        Dim previo = (cm.Opt_Validado_Usuario, cm.Opt_Metodo_EB, cm.Opt_LV_Reporte_Demanda, cm.Lista_Muros)
        Dim ruta = IO.Path.Combine(IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") & ".docx")
        Try
            cm.Opt_Validado_Usuario = True : cm.Lista_Muros = New List(Of Muro) From {m}
            For Each dem In {True, False}
                cm.Opt_Metodo_EB = If(dem, cMuros.eMetodoEB.Deformaciones, cMuros.eMetodoEB.Ambos)
                cm.Opt_LV_Reporte_Demanda = dem

                ' Pantalla
                Using f As New Form_06_01_ResultadosMuros()
                    Dim combo = CType(f.Controls.Find("Combo_Elementos", True).Single(), ComboBox)
                    combo.Items.Add("LVX") : combo.Text = "LVX"
                    Dim g = CType(f.Controls.Find("Tabla_Result_EB2", True).Single(), DataGridView)
                    Assert.AreEqual(If(dem, 6.0F, 15.0F), CSng(g.Rows(0).Cells(15).Value))
                    Assert.AreEqual(If(dem, 0.0F, 20.0F), CSng(g.Rows(0).Cells(16).Value))
                    Assert.AreEqual(If(dem, "Cumple", "Revisar"), CStr(g.Rows(0).Cells(18).Value))
                    Assert.AreEqual("Revisar", CStr(g.Rows(0).Cells(22).Value))
                    Assert.AreEqual(dem, g.Columns(15).HeaderText.Contains("Mu/4Vu"))
                End Using

                ' Auditoría (pantalla y su Excel)
                Dim priv = Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance
                Using f As New Form_Muros_AuditoriaEB()
                    f.GetType().GetMethod("LlenarResumen", priv).Invoke(f, {m})
                    Dim lbl = Function(n As String) CType(f.GetType().GetField(n, priv).GetValue(f), Label).Text
                    Assert.AreEqual(If(dem, 6.0, 20.0).ToString("0.00"), lbl("_lblLV_I_ReqTot"))
                    Assert.AreEqual(dem, lbl("_lblVeredicto_I").EndsWith(" Cumple"))
                    Using wb As New XLWorkbook()
                        Dim ws = wb.Worksheets.Add("a")
                        f.GetType().GetMethod("EscribirHojaAuditoria", priv).Invoke(f, {ws, m})
                        Dim fila = ws.CellsUsed(Function(c) c.GetString() = "LV Req Total").Single().Address.RowNumber
                        Assert.AreEqual(If(dem, 6.0, 20.0).ToString("0.00"), ws.Cell(fila, 2).GetString())
                    End Using
                End Using

                ' .docx
                ReporteRevisionService.GenerarReporte(p, New OpcionesReporteRevision With {
                    .IncluirCimentaciones = False, .IncluirColumnas = False, .IncluirVigas = False,
                    .IncluirLosas = False, .IncluirDetallesPlanos = False}, ruta)
                Using doc = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(ruta, False)
                    Dim texto = doc.MainDocumentPart.Document.Body.InnerText
                    Assert.AreEqual(dem, texto.Contains(MuroCService.NOTA_LV_DEMANDA))
                    Assert.AreEqual(Not dem, texto.Contains("LVXIzquierdo"), "el izquierdo cumple por demanda")
                    Assert.IsTrue(texto.Contains("LVXDerecho" & If(dem, 6.0, 15.0).ToString("0.00") & 3.0.ToString("0.00")))
                End Using
            Next
        Finally
            cm.Opt_Validado_Usuario = previo.Item1 : cm.Opt_Metodo_EB = previo.Item2
            cm.Opt_LV_Reporte_Demanda = previo.Item3 : cm.Lista_Muros = previo.Item4
            IO.File.Delete(ruta)
        End Try
    End Sub

End Class
