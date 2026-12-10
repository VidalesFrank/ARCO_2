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

        ' Sistema estructural desde sistema.clave = "MUROS_CONCRETO" → MCR.
        Assert.AreEqual(eSistemaEstructural.MCR, p.Info.SistemaEstructural, "sistema.clave MUROS_CONCRETO debe mapear a MCR")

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
                   """zonificacion"":{""aa"":0.15,""fa"":1.5,""tipoSuelo"":""D""}}"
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

    <TestMethod>
    Public Sub SistemaEstructural_MapeaClavesEstablesDelPlugin()
        Dim m As eSistemaEstructural
        Assert.IsTrue(ParametrosSismicosImportService.TryMapearSistemaEstructural("PORTICOS_CONCRETO", m))
        Assert.AreEqual(eSistemaEstructural.Porticos, m)
        Assert.IsTrue(ParametrosSismicosImportService.TryMapearSistemaEstructural("MUROS_CONCRETO", m))
        Assert.AreEqual(eSistemaEstructural.MCR, m)
        Assert.IsTrue(ParametrosSismicosImportService.TryMapearSistemaEstructural("COMBINADO_CONCRETO", m))
        Assert.AreEqual(eSistemaEstructural.Combinado, m)
        ' Case-insensitive.
        Assert.IsTrue(ParametrosSismicosImportService.TryMapearSistemaEstructural("muros_concreto", m))
        Assert.AreEqual(eSistemaEstructural.MCR, m)
        ' Clave desconocida (p. ej. plugin futuro con pórticos de acero) → False, no excepción.
        Assert.IsFalse(ParametrosSismicosImportService.TryMapearSistemaEstructural("PORTICOS_ACERO", m))
        Assert.IsFalse(ParametrosSismicosImportService.TryMapearSistemaEstructural("", m))
        Assert.IsFalse(ParametrosSismicosImportService.TryMapearSistemaEstructural(Nothing, m))
    End Sub

    <TestMethod>
    Public Sub CamelCase_TodasLasClavesDelPluginSeMapean()
        ' Regresión directa de lo que emite ExportArcoJson.cs: JsonNamingPolicy.CamelCase
        ' convierte Aa→aa, R0→r0, H→h, Ct→ct, T_el_X→t_el_X, VsX_kN→vsX_kN, …
        Dim dto = ParametrosSismicosImportService.Leer(RutaFixture("edificio_demo_v11.nsr10.arco.json"))
        Dim p As New Proyecto()
        ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=True)
        Dim ps = p.ParametrosSismicos

        ' Zonificación en minúscula.
        Assert.AreEqual(0.15, ps.Aa, 0.0001)
        Assert.AreEqual(0.20, ps.Av, 0.0001)
        Assert.AreEqual(1.50, ps.Fa, 0.0001)
        Assert.AreEqual(2.00, ps.Fv, 0.0001)
        ' Sistema con r0 en minúscula.
        Assert.AreEqual(5.0, ps.R0, 0.0001)
        ' Altura con h minúscula.
        Assert.AreEqual(61.62, ps.H, 0.001)
        ' Periodo aproximado con ct, cu.
        Assert.AreEqual(0.049, ps.Ct, 0.0001)
        Assert.AreEqual(1.27, ps.Cu, 0.0001)
        ' Periodos analíticos: t_el_X/t_cr_X (primer char baja, underscore intacto).
        Assert.AreEqual(1.42, ps.T_el_X, 0.0001)
        Assert.AreEqual(1.78, ps.T_cr_X, 0.0001)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    ' Esquema v1.1: perfiles de deriva por modo, resúmenes elástico/fisurado
    ' y P-Δ por piso. El v1.0 queda retrocompatible (los tests de arriba).
    ' ─────────────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub JsonV11_CargaPerfilesResumenesYPDelta()
        Dim dto = ParametrosSismicosImportService.Leer(RutaFixture("edificio_demo_v11.nsr10.arco.json"))
        Assert.AreEqual("1.1", dto.SchemaVersion)
        Assert.IsTrue(ParametrosSismicosImportService.EsVersion11(dto))

        Dim p As New Proyecto()
        ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=True)
        Dim ps = p.ParametrosSismicos

        ' Campos básicos v1.0 siguen llegando.
        Assert.AreEqual(eAMZ.INTERMEDIA, ps.ZAS, "zonaAmenaza 'Intermedia' (Title case) → eAMZ.INTERMEDIA")
        Assert.AreEqual(0.15, ps.Aa, 0.0001)
        Assert.AreEqual(61.62, ps.H, 0.001)

        ' Modos/modo preferido.
        Assert.AreEqual("Tangente", ps.ModoDerivaPreferido)
        Assert.IsNotNull(ps.ModosDerivaDisponibles)
        Assert.AreEqual(4, ps.ModosDerivaDisponibles.Length)
        CollectionAssert.AreEqual(New String() {"Entrepiso", "CentroMasa", "Verticales", "Tangente"}, ps.ModosDerivaDisponibles)

        ' Perfil elástico: Entrepiso y Tangente.
        Assert.IsNotNull(ps.PerfilDeriva_Elastico, "PerfilDeriva_Elastico no debe ser Nothing en v1.1")
        Assert.IsTrue(ps.PerfilDeriva_Elastico.CapturadoEn.HasValue)
        Assert.IsTrue(ps.PerfilDeriva_Elastico.Perfiles.ContainsKey("Entrepiso"))
        Assert.IsTrue(ps.PerfilDeriva_Elastico.Perfiles.ContainsKey("Tangente"))
        Dim entrepiso = ps.PerfilDeriva_Elastico.Perfiles("Entrepiso")
        Assert.AreEqual(2, entrepiso.X.Count)
        Assert.AreEqual("Story1", entrepiso.X(0).Piso)
        Assert.AreEqual(0.0012, entrepiso.X(0).Razon.Value, 0.00001)
        Assert.AreEqual(0.0036, entrepiso.X(0).Delta.Value, 0.00001)
        Assert.AreEqual(1, entrepiso.Y.Count)

        Dim tangente = ps.PerfilDeriva_Elastico.Perfiles("Tangente")
        Assert.AreEqual("P12", tangente.X(0).MuroCriticoLabel)
        Assert.IsTrue(tangente.X(0).AplicaTangencial.Value)

        ' Perfil fisurado: solo Entrepiso en el fixture.
        Assert.IsNotNull(ps.PerfilDeriva_Fisurado)
        Assert.IsTrue(ps.PerfilDeriva_Fisurado.Perfiles.ContainsKey("Entrepiso"))

        ' Resumen elástico.
        Assert.IsNotNull(ps.Resumen_Elastico)
        Assert.AreEqual("DERIVAS X", ps.Resumen_Elastico.ComboDerivaX)
        Assert.AreEqual(1.42, ps.Resumen_Elastico.TModalX.Value, 0.0001)
        Assert.AreEqual(10200.0, ps.Resumen_Elastico.VsX_kN.Value, 0.1)
        Assert.AreEqual(8650.0, ps.Resumen_Elastico.VdinX_kN.Value, 0.1)
        Assert.AreEqual(0.0092, ps.Resumen_Elastico.DerivaMaxX.Razon.Value, 0.00001)
        Assert.AreEqual("Story18", ps.Resumen_Elastico.DerivaMaxX.Piso)
        Assert.AreEqual(0.065, ps.Resumen_Elastico.QMaxX.Q.Value, 0.0001)
        Assert.AreEqual("Story5", ps.Resumen_Elastico.QMaxX.Piso)

        ' Resumen fisurado.
        Assert.IsNotNull(ps.Resumen_Fisurado)
        Assert.AreEqual(0.11, ps.Resumen_Fisurado.QMaxX.Q.Value, 0.0001)

        ' P-Δ elástico (Ok en todos los pisos del fixture).
        Assert.IsNotNull(ps.PDelta_Elastico)
        Assert.AreEqual(2, ps.PDelta_Elastico.X.Count)
        Assert.AreEqual("Story1", ps.PDelta_Elastico.X(0).Piso)
        Assert.AreEqual(0.0066, ps.PDelta_Elastico.X(0).Q.Value, 0.00001)
        Assert.AreEqual("Ok", ps.PDelta_Elastico.X(0).Veredicto)
        Assert.AreEqual(eVeredictoPDelta.Ok, ps.PDelta_Elastico.X(0).VeredictoEnum())

        ' P-Δ fisurado: Story6 con Amplificar y factor 1.124.
        Assert.IsNotNull(ps.PDelta_Fisurado)
        Dim pt = ps.PDelta_Fisurado.X(0)
        Assert.AreEqual("Story6", pt.Piso)
        Assert.AreEqual("Amplificar", pt.Veredicto)
        Assert.AreEqual(eVeredictoPDelta.Amplificar, pt.VeredictoEnum())
        Assert.AreEqual(1.124, pt.FactorAmplificacion.Value, 0.0001)
    End Sub

    <TestMethod>
    Public Sub JsonV10_NoCargaSnapshots_PeroSiLosBasicos()
        ' El fixture v1.0 original no trae derivas/resumenes/pdelta.
        Dim dto = ParametrosSismicosImportService.Leer(RutaFixture("edificio_demo.nsr10.arco.json"))
        Assert.AreEqual("1.0", dto.SchemaVersion)
        Assert.IsFalse(ParametrosSismicosImportService.EsVersion11(dto))

        Dim p As New Proyecto()
        ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=True)
        Assert.IsNull(p.ParametrosSismicos.PerfilDeriva_Elastico, "v1.0 no debe inventar snapshots")
        Assert.IsNull(p.ParametrosSismicos.Resumen_Elastico)
        Assert.IsNull(p.ParametrosSismicos.PDelta_Elastico)
        ' Pero los básicos sí llegan.
        Assert.AreEqual(61.62, p.ParametrosSismicos.H, 0.001)
    End Sub

    <TestMethod>
    Public Sub JsonV11_SoloResumenes_NoRompeNiFabricaPDelta()
        Dim json = "{""schemaVersion"":""1.1""," &
                   """resumenes"":{""elastico"":{""comboDerivaX"":""DER X"",""tModalX"":1.5," &
                   """derivaMaxX"":{""razon"":0.009,""piso"":""Story10""}," &
                   """qMaxX"":{""q"":0.04,""piso"":""Story3""}}}}"
        Dim ruta As String = Path.Combine(Path.GetTempPath(), "arco_ps_v11parcial_" & Guid.NewGuid().ToString("N") & ".json")
        File.WriteAllText(ruta, json)
        Try
            Dim dto = ParametrosSismicosImportService.Leer(ruta)
            Dim p As New Proyecto()
            ParametrosSismicosImportService.Aplicar(p.ParametrosSismicos, p.Info, dto, sobrescribirTodo:=True)
            Assert.IsNotNull(p.ParametrosSismicos.Resumen_Elastico)
            Assert.AreEqual("DER X", p.ParametrosSismicos.Resumen_Elastico.ComboDerivaX)
            Assert.IsNull(p.ParametrosSismicos.Resumen_Fisurado)
            Assert.IsNull(p.ParametrosSismicos.PerfilDeriva_Elastico)
            Assert.IsNull(p.ParametrosSismicos.PDelta_Elastico)
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

    <TestMethod>
    Public Sub Snapshots_PersistenEnEsm_RoundTrip()
        ' Garantiza que los campos nuevos + clases satélite sobreviven a BinaryFormatter.
        Dim dto = ParametrosSismicosImportService.Leer(RutaFixture("edificio_demo_v11.nsr10.arco.json"))
        Dim p1 As New Proyecto()
        ParametrosSismicosImportService.Aplicar(p1.ParametrosSismicos, p1.Info, dto, sobrescribirTodo:=True)

        Dim bf As New Runtime.Serialization.Formatters.Binary.BinaryFormatter()
        Using ms As New MemoryStream()
            bf.Serialize(ms, p1)
            ms.Position = 0
            Dim p2 = DirectCast(bf.Deserialize(ms), Proyecto)
            Dim ps2 = p2.ParametrosSismicos
            Assert.AreEqual("Tangente", ps2.ModoDerivaPreferido)
            Assert.IsNotNull(ps2.PerfilDeriva_Elastico)
            Assert.IsTrue(ps2.PerfilDeriva_Elastico.Perfiles.ContainsKey("Entrepiso"))
            Assert.AreEqual(2, ps2.PerfilDeriva_Elastico.Perfiles("Entrepiso").X.Count)
            Assert.AreEqual(0.065, ps2.Resumen_Elastico.QMaxX.Q.Value, 0.0001)
            Assert.AreEqual("Amplificar", ps2.PDelta_Fisurado.X(0).Veredicto)
        End Using
    End Sub

End Class
