Imports System.IO
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Importación de parámetros sísmicos desde el plugin NSR-10 para ETABS
''' (*.nsr10.arco.json, schemaVersion 1.0).
''' </summary>
<TestClass>
Public Class ParametrosSismicosImportTests

    Private Shared Function RutaFixture(nombre As String) As String
        Return Path.Combine(Path.GetDirectoryName(GetType(ParametrosSismicosImportTests).Assembly.Location),
                            "Fixtures", nombre)
    End Function

    <TestMethod>
    Public Sub JsonCompleto_MapeaTodosLosCampos()
        Dim dto = ParametrosSismicosImportService.Leer(RutaFixture("edificio_demo.nsr10.arco.json"))
        Assert.AreEqual("1.0", dto.SchemaVersion)

        Dim p As New Proyecto()
        Dim n = ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=True)
        Assert.IsTrue(n >= 20, $"Se esperaban al menos 20 campos aplicados, llegaron {n}.")

        Dim ps = p.ParametrosSismicos
        Assert.AreEqual(eAMZ.INTERMEDIA, ps.ZAS, "localizacion.zonaAmenaza → ZAS")
        Assert.AreEqual(eDisipasion.DMO, ps.NDE, "sistema.nde → NDE")
        Assert.AreEqual(eGrupoSuelo.D, p.Info.TipoSuelo)
        Assert.AreEqual(eGrupoUso.I, p.Info.GrupoUso)

        Assert.AreEqual(0.15, ps.Aa, 0.0001)
        Assert.AreEqual(0.20, ps.Av, 0.0001)
        Assert.AreEqual(1.50, ps.Fa, 0.0001)
        Assert.AreEqual(2.00, ps.Fv, 0.0001)
        Assert.AreEqual(1.00, ps.CoefI, 0.0001)

        Assert.AreEqual(5.0, ps.R0, 0.0001)
        Assert.AreEqual(1.0, ps.PhiA, 0.0001)
        Assert.AreEqual(0.9, ps.PhiP, 0.0001)
        Assert.AreEqual(1.0, ps.PhiR, 0.0001)
        Assert.AreEqual(4.5, ps.R, 0.0001, "R se recalcula de R₀·φa·φp·φr")

        Assert.AreEqual(61.62, ps.H, 0.001)
        Assert.AreEqual(0.049, ps.Ct, 0.0001)
        Assert.AreEqual(0.75, ps.Alpha, 0.0001)
        Assert.AreEqual(1.27, ps.Cu, 0.0001)
        Assert.AreEqual(1.07767, ps.Ta, 0.001, "Ta se recalcula de Ct·H^α")

        Assert.AreEqual(1.42, ps.T_el_X, 0.0001)
        Assert.AreEqual(1.38, ps.T_el_Y, 0.0001)
        Assert.AreEqual(1.85, ps.T_cr_X, 0.0001)
        Assert.AreEqual(1.79, ps.T_cr_Y, 0.0001)
    End Sub

    <TestMethod>
    Public Sub JsonParcial_SoloZonificacion_NoRevienta_NiRellenaElResto()
        Dim json = "{""schemaVersion"":""1.0""," &
                   """zonificacion"":{""Aa"":0.15,""Fa"":1.5,""tipoSuelo"":""D""}}"
        Dim ruta As String = Path.Combine(Path.GetTempPath(), "arco_ps_parcial_" & Guid.NewGuid().ToString("N") & ".json")
        File.WriteAllText(ruta, json)
        Try
            Dim dto = ParametrosSismicosImportService.Leer(ruta)
            Dim p As New Proyecto()
            Dim n = ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=True)
            Dim ps = p.ParametrosSismicos
            Assert.AreEqual(0.15, ps.Aa, 0.0001)
            Assert.AreEqual(1.5, ps.Fa, 0.0001)
            Assert.AreEqual(eGrupoSuelo.D, p.Info.TipoSuelo)
            ' Los campos que no vinieron se quedan en 0: no se inventan.
            Assert.AreEqual(0, ps.R0)
            Assert.AreEqual(0, ps.H)
            Assert.AreEqual(0, ps.T_cr_X)
            Assert.AreEqual(0, ps.T_cr_Y)
            Assert.IsTrue(n >= 3, $"Mínimo 3 campos aplicados (Aa, Fa, suelo); llegaron {n}.")
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

    <TestMethod>
    Public Sub Sobrescribir_False_PreservaLoCapturadoAMano()
        Dim dto = ParametrosSismicosImportService.Leer(RutaFixture("edificio_demo.nsr10.arco.json"))
        Dim p As New Proyecto()
        p.ParametrosSismicos.Aa = 0.25F
        p.ParametrosSismicos.T_cr_X = 2.5F
        ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=False)

        ' Los que había se conservan.
        Assert.AreEqual(0.25, p.ParametrosSismicos.Aa, 0.0001)
        Assert.AreEqual(2.5, p.ParametrosSismicos.T_cr_X, 0.0001)
        ' Los que estaban vacíos se llenan.
        Assert.AreEqual(0.20, p.ParametrosSismicos.Av, 0.0001)
        Assert.AreEqual(1.79, p.ParametrosSismicos.T_cr_Y, 0.0001)
        Assert.AreEqual(61.62, p.ParametrosSismicos.H, 0.001)
    End Sub

    <TestMethod>
    Public Sub SchemaVersionNoSoportada_LanzaInvalidOperation()
        Dim json = "{""schemaVersion"":""2.0""}"
        Dim ruta As String = Path.Combine(Path.GetTempPath(), "arco_ps_schemaviejo_" & Guid.NewGuid().ToString("N") & ".json")
        File.WriteAllText(ruta, json)
        Try
            Assert.ThrowsException(Of InvalidOperationException)(
                Sub() ParametrosSismicosImportService.Leer(ruta))
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

    <TestMethod>
    Public Sub TieneDatosPrevios_ReflejaCampos()
        Dim ps As New cParametrosSismicos
        Assert.IsFalse(ParametrosSismicosImportService.TieneDatosPrevios(ps))
        ps.T_cr_X = 1.5F
        Assert.IsTrue(ParametrosSismicosImportService.TieneDatosPrevios(ps))
    End Sub

End Class
