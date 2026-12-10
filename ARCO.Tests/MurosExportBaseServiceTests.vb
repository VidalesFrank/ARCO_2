Imports System.IO
Imports System.Linq
Imports ClosedXML.Excel
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Exportación de la base de análisis de muros (una fila por extremo I/D de la sección
''' de base). Reglas que fijamos con el ingeniero el 2026-12-07:
'''  · siempre dos filas por muro calculado (I y D) — es la unidad para la regresión σ↔c.
'''  · columnas numéricas crudas, sin formato C/D ni semáforos — alimentan pandas/SQL.
'''  · ratios Ratio_C_Clim y Ratio_Sigma_020fc son los x/y candidatos de la regresión.
'''
''' Aquí probamos el export en formato (ConstruirXlsx) y los filtros de Recopilar en
''' extremos simples (proyecto vacío, muros sin Ref_Modificado). El camino con el motor
''' DI completo está cubierto implícitamente por el servicio de Resultados (reutilizan
''' MuroCService.DetalleAuditoria) y por los tests manuales del ingeniero.
''' </summary>
<TestClass>
Public Class MurosExportBaseServiceTests

    Private Shared Function Fila(label As String, ext As String,
                                 c As Single, cLim As Single,
                                 sigma As Single, fc As Single) As MurosExportBaseService.FilaExportBase
        Dim f As New MurosExportBaseService.FilaExportBase With {
            .Label = label, .Direccion = "X", .Extremo = ext, .PisoBase = "Story1",
            .ZBase = 0, .Lw = 4, .Tw = 0.25F, .Hw = 20, .Hw_Lw = 5, .Ag = 1.0F,
            .Fc = fc, .Fy = 420, .NDE = "DMO",
            .RhoVertAlma = 0.5F, .AsVertAlma = 1250, .RhoColEB = 1.2F, .AsEB = 1200,
            .L_EB_Col = 0.5F, .L_EB_Req = 0.4F, .LV_Req_Def = 3.0F, .LV_Req_Esf = 0,
            .TipoEBCol = "Especial", .TipoEBReq = "Especial",
            .Du_Hw = 0.007F, .C_Lim = cLim,
            .C = c, .ComboC = "SX+", .Pu_C = 1500, .Mu_C = 2500, .Vu_C = 300, .MuSobre4Vu_C = 2.08F,
            .ComboSigma = "1.4CM", .Pu_Sigma = 3000, .Mu_Sigma = 2000, .Vu_Sigma = 50,
            .SigmaMax = sigma, .Limite_020fc = 0.2F * fc, .Limite_015fc = 0.15F * fc,
            .Pmax = 3000, .Pmin = -200, .Vmax = 400, .Mmax = 3500, .MuSobre4Vu_Env = 2.2F,
            .CumpleFlexo = True
        }
        f.C_sobre_Clim = If(cLim > 0, c / cLim, 0)
        f.Sigma_sobre_020fc = If(fc > 0, sigma / (0.2F * fc), 0)
        f.Sigma_sobre_015fc = If(fc > 0, sigma / (0.15F * fc), 0)
        f.PideEBDef = f.C_sobre_Clim >= 1.0F
        f.PideEBEsf = f.Sigma_sobre_020fc >= 1.0F
        f.SuspendeEB = f.Sigma_sobre_015fc < 1.0F
        Return f
    End Function

    <TestMethod>
    Public Sub Recopilar_ProyectoVacio_DevuelveListaVacia()
        Dim p As New Proyecto()
        Dim filas = MurosExportBaseService.Recopilar(p)
        Assert.AreEqual(0, filas.Count)
    End Sub

    <TestMethod>
    Public Sub Recopilar_MurosSinRefModificado_SeOmiten()
        Dim p As New Proyecto()
        Dim m As New Muro With {.Name = "P1", .Label = "MW1", .Lw = 4, .tw = 0.25F,
                                .Ref_Modificado_Muros = False}
        m.Lista_Secciones.Add(New SeccionMuro With {.Coor_Z_Bot = 0, .Lw_Planos = 4, .tw_Planos = 0.25F})
        p.Elementos.Muros.Lista_Muros.Add(m)

        Dim filas = MurosExportBaseService.Recopilar(p)
        Assert.AreEqual(0, filas.Count,
                        "Un muro con Ref_Modificado_Muros=False no debe aparecer en la exportación de análisis")
    End Sub

    <TestMethod>
    Public Sub ConstruirXlsx_EncabezadosEnPrimeraFila()
        Dim wb = MurosExportBaseService.ConstruirXlsx(New List(Of MurosExportBaseService.FilaExportBase))
        Try
            Dim ws = wb.Worksheet(1)
            Assert.AreEqual("BaseMuros", ws.Name)
            Assert.AreEqual("Label", ws.Cell(1, 1).GetString())
            Assert.AreEqual("Direccion", ws.Cell(1, 2).GetString())
            Assert.AreEqual("Extremo", ws.Cell(1, 3).GetString())
            Assert.AreEqual("C_Lim_m", ws.Cell(1, 25).GetString())
            Assert.AreEqual("C_m", ws.Cell(1, 26).GetString())
            Assert.AreEqual("Combo_C", ws.Cell(1, 27).GetString())
            Assert.AreEqual("Combo_Sigma", ws.Cell(1, 32).GetString())
            Assert.AreEqual("Sigma_MPa", ws.Cell(1, 36).GetString())
            Assert.AreEqual("Ratio_C_Clim", ws.Cell(1, 48).GetString())
            Assert.AreEqual("Ratio_Sigma_020fc", ws.Cell(1, 49).GetString())
            Assert.AreEqual("Ratio_Sigma_015fc", ws.Cell(1, 50).GetString())
            Assert.AreEqual("LV_Criterio", ws.Cell(1, 51).GetString())
        Finally
            wb.Dispose()
        End Try
    End Sub

    <TestMethod>
    Public Sub ConstruirXlsx_DosFilas_PorMuroYExtremoSeEscriben()
        Dim filas = New List(Of MurosExportBaseService.FilaExportBase) From {
            Fila("MW1", "I", c:=0.6F, cLim:=0.8F, sigma:=4.0F, fc:=28),
            Fila("MW1", "D", c:=0.9F, cLim:=0.8F, sigma:=6.5F, fc:=28)
        }
        Dim wb = MurosExportBaseService.ConstruirXlsx(filas)
        Try
            Dim ws = wb.Worksheet(1)
            Assert.AreEqual("MW1", ws.Cell(2, 1).GetString())
            Assert.AreEqual("I", ws.Cell(2, 3).GetString())
            Assert.AreEqual("MW1", ws.Cell(3, 1).GetString())
            Assert.AreEqual("D", ws.Cell(3, 3).GetString())
            Assert.AreEqual(0.6, ws.Cell(2, 26).GetDouble(), 0.0001, "c del extremo I")
            Assert.AreEqual(0.9, ws.Cell(3, 26).GetDouble(), 0.0001, "c del extremo D")
            Assert.AreEqual(0.75, ws.Cell(2, 48).GetDouble(), 0.001, "Ratio c/c_lim I = 0.6/0.8")
            Assert.AreEqual(1.125, ws.Cell(3, 48).GetDouble(), 0.001, "Ratio c/c_lim D = 0.9/0.8")
        Finally
            wb.Dispose()
        End Try
    End Sub

    <TestMethod>
    Public Sub RatiosYVeredictos_C_sobre_Clim_ActivaPideEBDef()
        Dim fPide = Fila("A", "I", c:=1.0F, cLim:=0.8F, sigma:=0, fc:=28)
        Dim fNoPide = Fila("B", "I", c:=0.5F, cLim:=0.8F, sigma:=0, fc:=28)
        Assert.IsTrue(fPide.PideEBDef)
        Assert.IsFalse(fNoPide.PideEBDef)
        Assert.AreEqual(1.25F, fPide.C_sobre_Clim, 0.001)
        Assert.AreEqual(0.625F, fNoPide.C_sobre_Clim, 0.001)
    End Sub

    <TestMethod>
    Public Sub RatiosYVeredictos_Sigma020fc_ActivaPideEBEsf_015fc_LevantaSuspension()
        ' 0.2·28 = 5.6; 0.15·28 = 4.2
        Dim fAlto = Fila("A", "I", c:=0, cLim:=1, sigma:=6.0F, fc:=28)   ' σ > 0.20fc → pide EB
        Dim fBajo = Fila("B", "I", c:=0, cLim:=1, sigma:=3.0F, fc:=28)   ' σ < 0.15fc → suspende
        Dim fMedio = Fila("C", "I", c:=0, cLim:=1, sigma:=5.0F, fc:=28)  ' entre 0.15 y 0.20
        Assert.IsTrue(fAlto.PideEBEsf)
        Assert.IsFalse(fAlto.SuspendeEB, "σ ≥ 0.15fc no suspende")
        Assert.IsFalse(fBajo.PideEBEsf)
        Assert.IsTrue(fBajo.SuspendeEB, "σ < 0.15fc levanta EB previo")
        Assert.IsFalse(fMedio.PideEBEsf)
        Assert.IsFalse(fMedio.SuspendeEB, "en zona intermedia no aplica ninguna de las dos")
    End Sub

    <TestMethod>
    Public Sub ConstruirXlsx_FilaConNaN_NoLanzaExcepcion()
        ' Regresión 2026-12-07: ClosedXML rechaza NaN/Infinity. El motor de c y el
        ' Hw de .esm viejos pueden propagarlos; el helper Safe() los aterriza en 0.
        Dim f = Fila("MW_NaN", "I", c:=0.5F, cLim:=0.8F, sigma:=4.0F, fc:=28)
        f.Hw = Single.NaN
        f.MuSobre4Vu_Env = Single.PositiveInfinity
        f.C_sobre_Clim = Single.NaN
        f.Sigma_sobre_020fc = Single.PositiveInfinity

        Dim wb = MurosExportBaseService.ConstruirXlsx({f})
        Try
            Dim ws = wb.Worksheet(1)
            Assert.AreEqual(0.0, ws.Cell(2, 8).GetDouble(), 0.0001, "Hw NaN → 0")
            Assert.AreEqual(0.0, ws.Cell(2, 43).GetDouble(), 0.0001, "MuSobre4Vu_Env +Inf → 0")
            Assert.AreEqual(0.0, ws.Cell(2, 48).GetDouble(), 0.0001, "Ratio_C_Clim NaN → 0")
            Assert.AreEqual(0.0, ws.Cell(2, 49).GetDouble(), 0.0001, "Ratio_Sigma_020fc +Inf → 0")
        Finally
            wb.Dispose()
        End Try
    End Sub

    <TestMethod>
    Public Sub ExportarAArchivo_EscribeAlDiscoYDevuelveConteo()
        Dim p As New Proyecto()
        Dim ruta As String = Path.Combine(Path.GetTempPath(),
                                           "arco_base_muros_" & Guid.NewGuid().ToString("N") & ".xlsx")
        Try
            Dim n = MurosExportBaseService.ExportarAArchivo(p, ruta)
            Assert.AreEqual(0, n, "Proyecto sin muros → cero filas")
            Assert.IsTrue(File.Exists(ruta), "Siempre debe haber archivo (vacío pero válido)")
            Using wb As New XLWorkbook(ruta)
                Assert.AreEqual("BaseMuros", wb.Worksheet(1).Name)
                ' Encabezados presentes incluso sin filas.
                Assert.AreEqual("Label", wb.Worksheet(1).Cell(1, 1).GetString())
            End Using
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

End Class
