Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Collections.Generic
Imports ARCO

''' <summary>
''' Reporte de Revisión de Nervios: qué entra, qué C/D se lee por zona y el
''' veredicto del "Resumen Completo" (una fila por nervio).
''' </summary>
<TestClass>
Public Class NervioReporteServiceTests

    Private Shared Function Tramo(label As String,
                                  cdI As Double, cdC As Double, cdD As Double,
                                  cdVI As Double, cdVD As Double,
                                  Optional phiMn As Double = 10.0,
                                  Optional phiVn As Double = 20.0) As cFrameNervio
        Return New cFrameNervio With {
            .ObjectLabel = label,
            .PhiMn_Sup_I = phiMn, .PhiMn_Inf_C = phiMn, .PhiMn_Sup_D = phiMn,
            .PhiVn_I = phiVn, .PhiVn_D = phiVn,
            .CD_M_Sup_I = cdI, .CD_M_Inf_C = cdC, .CD_M_Sup_D = cdD,
            .CD_Cortante_I = cdVI, .CD_Cortante_D = cdVD
        }
    End Function

    Private Shared Function Nervio(nombre As String, ParamArray tramos As cFrameNervio()) As cNervio
        Return New cNervio With {.Nombre = nombre, .Piso = "P1", .Frames = New List(Of cFrameNervio)(tramos)}
    End Function

    ' ── ZonaCD ──────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub ZonaCD_SentinelaYNoFinitosSonNoAplica()
        Assert.IsTrue(Double.IsNaN(NervioReporteService.ZonaCD(99.0)))
        Assert.IsTrue(Double.IsNaN(NervioReporteService.ZonaCD(Double.NaN)))
        Assert.IsTrue(Double.IsNaN(NervioReporteService.ZonaCD(Double.PositiveInfinity)))
        Assert.AreEqual(1.2, NervioReporteService.ZonaCD(1.2), 0.000001)
    End Sub

    <TestMethod>
    Public Sub ZonaCD_CeroEsDemandaSinRefuerzo_NoCumple()
        ' Antes se mostraba "—" y el tramo pasaba como si cumpliera.
        Assert.AreEqual(0.0, NervioReporteService.ZonaCD(0.0))
        Assert.IsTrue(NervioReporteService.NoCumple(0.0))
    End Sub

    <TestMethod>
    Public Sub NoCumple_UsaElUmbralUnico()
        ' 0.898 se imprime 0.90: debe cumplir (UMBRAL_CD = 0.895). Con 0.9 fijo no cumplía.
        Assert.IsFalse(NervioReporteService.NoCumple(0.898))
        Assert.IsTrue(NervioReporteService.NoCumple(0.894))
        Assert.IsFalse(NervioReporteService.NoCumple(Double.NaN))
    End Sub

    <TestMethod>
    Public Sub CDCortante_SinPhiVnEsNoAplica()
        Dim fn = Tramo("1", 1.5, 1.5, 1.5, 0.5, 0.5, phiVn:=0)
        Assert.IsTrue(Double.IsNaN(NervioReporteService.CDCorI(fn)))
        Assert.IsTrue(NervioReporteService.CumpleCortanteTramo(fn))
        Assert.IsFalse(NervioReporteService.CortanteCalculado(fn))
    End Sub

    ' ── Por tramo ───────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub ObservacionFlexion_MarcaZonaSinRefuerzo()
        Dim fn = Tramo("1", 0.0, 1.2, 0.8, 2, 2)
        fn.PhiMn_Sup_I = 0
        Assert.AreEqual("En apoyo I por M(-) (sin refuerzo) y apoyo D por M(-)",
                        NervioReporteService.ObservacionFlexion(fn))
        Assert.IsFalse(NervioReporteService.CumpleFlexionTramo(fn))
    End Sub

    <TestMethod>
    Public Sub TramoLabel_EjesOLabel()
        Dim fn = Tramo("F12", 1, 1, 1, 1, 1)
        Assert.AreEqual("F12", NervioReporteService.TramoLabel(fn))
        fn.EjeApoyo_I = "A" : fn.EjeApoyo_D = "B"
        Assert.AreEqual("A-B", NervioReporteService.TramoLabel(fn))
    End Sub

    ' ── Resumen completo ────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Resumen_NervioSinTramosCalculadosSeOmite()
        Dim n = Nervio("N1", Tramo("1", 0, 0, 0, 0, 0, phiMn:=0, phiVn:=0))
        Assert.IsNull(NervioReporteService.ResumenNervio(n))
        Dim c As New cNervios()
        c.Elementos.Add(n)
        Assert.AreEqual(0, NervioReporteService.ResumenCompleto(c).Count)
    End Sub

    <TestMethod>
    Public Sub Resumen_MinimosYGobernante()
        Dim t1 = Tramo("1", 1.4, 1.1, 99.0, 2.0, 1.5)
        t1.EjeApoyo_I = "A" : t1.EjeApoyo_D = "B"
        Dim t2 = Tramo("2", 1.2, 99.0, 1.3, 1.05, 3.0)
        t2.EjeApoyo_I = "B" : t2.EjeApoyo_D = "C"
        Dim f = NervioReporteService.ResumenNervio(Nervio("N1", t1, t2))

        Assert.AreEqual(1.2, f.CDNegMin, 0.000001)
        Assert.AreEqual(1.1, f.CDPosMin, 0.000001)
        Assert.AreEqual(1.05, f.CDCortanteMin, 0.000001)
        Assert.AreEqual(1.05, f.CDGobernante, 0.000001)
        Assert.AreEqual("B-C · cortante I", f.Gobierna)
        Assert.AreEqual("2/2", f.TramosTexto)
        Assert.AreEqual(NervioReporteService.EstadoRevision.OK, f.Estado)
    End Sub

    <TestMethod>
    Public Sub Resumen_FallaFlexion_Revisar()
        Dim f = NervioReporteService.ResumenNervio(Nervio("N1", Tramo("1", 0.8, 1.2, 1.2, 2, 2)))
        Assert.AreEqual(NervioReporteService.EstadoRevision.Revisar, f.EstadoFlexion)
        Assert.AreEqual(NervioReporteService.EstadoRevision.OK, f.EstadoCortante)
        Assert.AreEqual(NervioReporteService.EstadoRevision.Revisar, f.Estado)
    End Sub

    <TestMethod>
    Public Sub Resumen_FallaCortante_Revisar()
        Dim f = NervioReporteService.ResumenNervio(Nervio("N1", Tramo("1", 1.2, 1.2, 1.2, 1.5, 0.7)))
        Assert.AreEqual(NervioReporteService.EstadoRevision.OK, f.EstadoFlexion)
        Assert.AreEqual(NervioReporteService.EstadoRevision.Revisar, f.EstadoCortante)
        Assert.AreEqual(NervioReporteService.EstadoRevision.Revisar, f.Estado)
    End Sub

    <TestMethod>
    Public Sub Resumen_TramoSinCalcular_Pendiente()
        Dim ok = Tramo("1", 1.2, 1.2, 1.2, 2, 2)
        Dim sinCalc = Tramo("2", 0, 0, 0, 0, 0, phiMn:=0, phiVn:=0)
        Dim f = NervioReporteService.ResumenNervio(Nervio("N1", ok, sinCalc))
        Assert.AreEqual("1/2", f.TramosTexto)
        Assert.AreEqual(NervioReporteService.EstadoRevision.Pendiente, f.Estado)
    End Sub

    <TestMethod>
    Public Sub Resumen_FallaTienePrioridadSobrePendiente()
        Dim malo = Tramo("1", 0.5, 1.2, 1.2, 2, 2)
        Dim sinCalc = Tramo("2", 0, 0, 0, 0, 0, phiMn:=0, phiVn:=0)
        Dim f = NervioReporteService.ResumenNervio(Nervio("N1", malo, sinCalc))
        Assert.AreEqual(NervioReporteService.EstadoRevision.Revisar, f.Estado)
    End Sub

    <TestMethod>
    Public Sub Resumen_SinCortanteCalculado_SinDatosYPendiente()
        Dim f = NervioReporteService.ResumenNervio(Nervio("N1", Tramo("1", 1.2, 1.2, 1.2, 0, 0, phiVn:=0)))
        Assert.AreEqual(NervioReporteService.EstadoRevision.SinDatos, f.EstadoCortante)
        Assert.AreEqual(NervioReporteService.EstadoRevision.Pendiente, f.Estado)
        Assert.IsTrue(Double.IsNaN(f.CDCortanteMin))
    End Sub

    <TestMethod>
    Public Sub Resumen_UsaNombrePlanoSiExiste()
        Dim n = Nervio("N1", Tramo("1", 1.2, 1.2, 1.2, 2, 2))
        n.NombrePlano = "NV-3"
        Assert.AreEqual("NV-3", NervioReporteService.ResumenNervio(n).Nombre)
    End Sub

    ' ── Formulario: las tres pestañas se llenan con datos ───────────────────

    <TestMethod>
    Public Sub Formulario_LlenaLasTresPestanas()
        Dim c As New cNervios()
        c.Elementos.Add(Nervio("N1", Tramo("1", 1.2, 1.2, 1.2, 2, 2), Tramo("2", 0.7, 1.2, 1.2, 2, 2)))
        c.Elementos.Add(Nervio("N2", Tramo("3", 0, 0, 0, 0, 0, phiMn:=0, phiVn:=0)))

        Using frm As New Form_Reporte_Resumen_Nervios()
            frm.Nervios = c
            Dim t = GetType(Form_Reporte_Resumen_Nervios)
            Dim flags = Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance
            t.GetMethod("CargarTodo", flags).Invoke(frm, Nothing)

            Dim dgvF = CType(t.GetField("_DgvFlexion", flags).GetValue(frm), Windows.Forms.DataGridView)
            Dim dgvV = CType(t.GetField("_DgvCortante", flags).GetValue(frm), Windows.Forms.DataGridView)
            Dim dgvC = CType(t.GetField("_DgvCompleto", flags).GetValue(frm), Windows.Forms.DataGridView)
            Assert.AreEqual(2, dgvF.Rows.Count)
            Assert.AreEqual(2, dgvV.Rows.Count)
            Assert.AreEqual(1, dgvC.Rows.Count)
            Assert.AreEqual("Revisar", dgvC.Rows(0).Cells("Estado").Value)
            Assert.AreEqual("2 · apoyo I M(-)", dgvC.Rows(0).Cells("Gobierna").Value)
        End Using
    End Sub

    ' ── Veredicto del tramo (NervioService.CumpleTramo) ─────────────────────

    <TestMethod>
    Public Sub CumpleTramo_UmbralUnicoYSentinelas()
        Assert.IsTrue(NervioService.CumpleTramo(Tramo("1", 0.898, 99.0, 1.0, 99.0, 1.0)))
        Assert.IsFalse(NervioService.CumpleTramo(Tramo("1", 1.0, 1.0, 1.0, 1.0, 0.894)))
        Assert.IsFalse(NervioService.CumpleTramo(Tramo("1", 0.0, 1.0, 1.0, 1.0, 1.0)))
    End Sub

End Class
