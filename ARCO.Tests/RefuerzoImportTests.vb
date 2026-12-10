Imports System.IO
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Importador de refuerzo existente (arco-refuerzo/1.0). Cubre:
'''   - Lectura y validación del esquema.
'''   - Emparejamiento por Story|Label.
'''   - Reglas de sobrescritura y Ref_Modificado.
'''   - Normalización B ≤ H con giro de ramas en columnas (decisión 2026-12-04).
'''   - Conteos de emparejamiento contra la tabla del prompt para cada
'''     estructura real (E-01..E-06) cargada en ARCO.Tests/Fixtures/refuerzo/.
''' </summary>
<TestClass>
Public Class RefuerzoImportTests

    Private Shared Function RutaFixture(nombre As String) As String
        Return Path.Combine(Path.GetDirectoryName(GetType(RefuerzoImportTests).Assembly.Location),
                            "Fixtures", "refuerzo", nombre)
    End Function

    Private Shared Function LeerFixture(estructura As String) As RefuerzoImportRootDTO
        Return RefuerzoImportService.Leer(RutaFixture(estructura & "_Refuerzo_ARCO.json"))
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Lectura y validación
    ' ─────────────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Leer_E05_DeserializaYValidaEsquema()
        Dim dto = LeerFixture("E-05")
        Assert.AreEqual("arco-refuerzo/1.0", dto.Esquema)
        Assert.AreEqual("E-05", dto.Estructura)
        Assert.IsTrue(dto.Vigas.Count > 0, "Debe traer vigas")
        Assert.IsTrue(dto.Columnas.Count > 0, "Debe traer columnas")
    End Sub

    <TestMethod>
    Public Sub Leer_EsquemaInvalido_LanzaInvalidOperation()
        Dim json = "{""esquema"":""arco-refuerzo/2.0"",""proyecto"":""X"",""estructura"":""E-01""}"
        Dim ruta As String = Path.Combine(Path.GetTempPath(), "arco_rfimp_" & Guid.NewGuid().ToString("N") & ".json")
        File.WriteAllText(ruta, json)
        Try
            Assert.ThrowsException(Of InvalidOperationException)(
                Sub() RefuerzoImportService.Leer(ruta))
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

    <TestMethod>
    Public Sub Leer_EsquemaIntermedioDelExtractor_MencionaArchivoFusionado()
        ' El extractor produce arco-refuerzo-vigas/0.1 y arco-refuerzo-columnas/0.1
        ' antes de emparejar con ETABS; ARCO solo lee el fusionado arco-refuerzo/1.0.
        ' El mensaje de error debe explicarlo para no desorientar al ingeniero.
        For Each esquema In {"arco-refuerzo-columnas/0.1", "arco-refuerzo-vigas/0.1"}
            Dim json = $"{{""esquema"":""{esquema}""}}"
            Dim ruta As String = Path.Combine(Path.GetTempPath(), "arco_rfimp_" & Guid.NewGuid().ToString("N") & ".json")
            File.WriteAllText(ruta, json)
            Try
                Dim ex = Assert.ThrowsException(Of InvalidOperationException)(
                    Sub() RefuerzoImportService.Leer(ruta))
                StringAssert.Contains(ex.Message, "E-0X_Refuerzo_ARCO.json",
                                       "El error debe apuntar al archivo fusionado que ARCO sí entiende.")
                StringAssert.Contains(ex.Message, "INTERMEDIO",
                                       "Debe decir explícitamente que ese es el archivo intermedio.")
            Finally
                If File.Exists(ruta) Then File.Delete(ruta)
            End Try
        Next
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Emparejamiento por estructura: conteos del prompt
    ' ─────────────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Emparejar_CadaEstructura_RespetaConteosDelPrompt()
        ' Prompt sección 2: una fila por estructura con vigas/columnas en el JSON
        ' y ambigüos esperados. Solo validamos lo del JSON (no simulamos frames
        ' de ARCO aquí; para eso está el test con proyecto sintético abajo).
        Dim esperados = New Dictionary(Of String, (NVigas As Integer, NAmbiguas As Integer, NColumnas As Integer)) From {
            {"E-01", (150, 0, 155)},
            {"E-02", (320, 6, 316)},
            {"E-03", (235, 0, 228)},
            {"E-04", (114, 0, 115)},
            {"E-05", (70, 0, 35)},
            {"E-06", (64, 0, 21)}
        }
        For Each kv In esperados
            Dim dto = LeerFixture(kv.Key)
            Assert.AreEqual(kv.Value.NVigas, dto.Vigas.Count, $"{kv.Key} vigas")
            Assert.AreEqual(kv.Value.NColumnas, dto.Columnas.Count, $"{kv.Key} columnas")
            Dim ambigs = dto.Vigas.Where(Function(v) String.Equals(v.MatchQuality, "ambiguo", StringComparison.OrdinalIgnoreCase)).Count()
            Assert.AreEqual(kv.Value.NAmbiguas, ambigs, $"{kv.Key} vigas ambiguas")
        Next
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Reglas de aplicación
    ' ─────────────────────────────────────────────────────────────────────

    Private Shared Function ProyectoConFrame(story As String, label As String) As Proyecto
        Dim p As New Proyecto()
        Dim v As New cViga
        Dim f As New cFrame With {.Story = story, .ObjectLabel = label}
        If v.Frames Is Nothing Then v.Frames = New List(Of cFrame)
        v.Frames.Add(f)
        p.Elementos.Vigas.Vigas.Add(v)
        Return p
    End Function

    Private Shared Function ProyectoConColumna(piso As String, label As String, bPlano As Single, hPlano As Single) As Proyecto
        Dim p As New Proyecto()
        Dim col As New Columna With {.Name_Elemento = label, .Name_Label = label}
        Dim t As New Tramo_Columna With {.Name_Elemento = label, .Piso = piso, .B_Plano = bPlano, .H_Plano = hPlano}
        col.Lista_Tramos_Columnas.Add(t)
        p.Elementos.Columnas.Lista_Columnas.Add(col)
        Return p
    End Function

    Private Shared Sub AgregarTramoColumna(p As Proyecto, piso As String, label As String, zi As Single, zf As Single)
        Dim col = p.Elementos.Columnas.Lista_Columnas.FirstOrDefault(Function(k) k.Name_Elemento = label)
        If col Is Nothing Then
            col = New Columna With {.Name_Elemento = label, .Name_Label = label}
            p.Elementos.Columnas.Lista_Columnas.Add(col)
        End If
        Dim t As New Tramo_Columna With {.Name_Elemento = label, .Piso = piso, .B_Plano = 0.6, .H_Plano = 0.7,
                                          .Coordenadas = New Tramo_Columna.cCoordenadasElemento With {.Zi = zi, .Zf = zf}}
        col.Lista_Tramos_Columnas.Add(t)
    End Sub

    <TestMethod>
    Public Sub Aplicar_Ambiguo_NuncaEscribe()
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO) From {
            New RefuerzoVigaDTO With {.Story = "P01", .Label = "B1", .MatchQuality = "ambiguo",
                                      .Zonas = New RefuerzoZonasDTO With {
                                          .Izq = New RefuerzoZonaDTO With {.Superior = New Dictionary(Of String, Integer) From {{"#7", 2}}}}}
        }
        dto.Columnas = New List(Of RefuerzoColumnaDTO)

        Dim p = ProyectoConFrame("P01", "B1")
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Assert.AreEqual(AccionImport.Revisar, res.Vigas(0).Accion, "ambiguo debe quedar en Revisar")

        Dim st = RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Assert.AreEqual(0, st.VigasAplicadas, "ambiguo no se aplica")
        Dim frame = p.Elementos.Vigas.Vigas(0).Frames(0)
        Assert.IsFalse(frame.Ref_Modificado, "Ref_Modificado no se marca si no se aplicó nada")
    End Sub

    <TestMethod>
    Public Sub Aplicar_BarraColumnaNoImportable_SeReporta_YElResto_SeImporta()
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P01", .Label = "C1", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {
                                             .Barras = New Dictionary(Of String, Integer) From {{"#7", 4}, {"#9", 2}}}}
        }
        Dim p = ProyectoConColumna("P01", "C1", 0.3, 0.4)
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Assert.IsTrue(res.Columnas(0).BarrasNoImportables, "la columna debe quedar marcada con BarrasNoImportables")

        Dim st = RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Dim t = p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas(0)
        Assert.AreEqual(4, t.Refuerzo_Col_Top.Barras_7, "#7 se importa")
        Assert.IsTrue(st.CeldasNoImportables >= 1, "la #9 debe contarse como no importable")
    End Sub

    <TestMethod>
    Public Sub Aplicar_RamasConBMayorQueH_SeGiranParaMantenerBMenorIgualH()
        ' Convención ARCO: B ≤ H siempre. Si al importar vemos que B_Plano > H_Plano
        ' en el tramo, invertimos para que la convención se mantenga, y por tanto
        ' cruzamos Num_Ramas_Largo ↔ Num_Ramas_Corto.
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P01", .Label = "C1", .MatchQuality = "exacto",
                                         .Estribos = New RefuerzoEstribosColumnaDTO With {.Barra = "#3", .RamasLargo = 5, .RamasCorto = 3}}
        }
        Dim p = ProyectoConColumna("P01", "C1", bPlano:=0.8, hPlano:=0.4)   ' B > H → requiere giro
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Dim t = p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas(0)
        Assert.AreEqual(3, t.Num_Ramas_Largo, "ramas giradas: Largo recibe el valor que vino como Corto")
        Assert.AreEqual(5, t.Num_Ramas_Corto, "ramas giradas: Corto recibe el valor que vino como Largo")
        Assert.IsTrue(res.Columnas(0).RamasGiradas, "la flag RamasGiradas debe quedar en True")
    End Sub

    <TestMethod>
    Public Sub Aplicar_RamasConBMenorQueH_NoSeGiran()
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P01", .Label = "C1", .MatchQuality = "exacto",
                                         .Estribos = New RefuerzoEstribosColumnaDTO With {.Barra = "#3", .RamasLargo = 5, .RamasCorto = 3}}
        }
        Dim p = ProyectoConColumna("P01", "C1", bPlano:=0.4, hPlano:=0.8)   ' B < H → mapeo directo
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Dim t = p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas(0)
        Assert.AreEqual(5, t.Num_Ramas_Largo)
        Assert.AreEqual(3, t.Num_Ramas_Corto)
        Assert.IsFalse(res.Columnas(0).RamasGiradas)
    End Sub

    <TestMethod>
    Public Sub Aplicar_PropagaNombrePlanoRotuloALaViga_SiNoFueEditadoAMano()
        ' La lista del módulo de vigas muestra cViga.NombreDisplay, que usa NombrePlano
        ' antes que el Nombre autogenerado. Al importar, la viga debe quedar marcada
        ' con el rótulo del plano (ej. "V-L") para que el ingeniero la reconozca.
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO) From {
            New RefuerzoVigaDTO With {.Story = "P01", .Label = "B1", .MatchQuality = "exacto",
                                      .Zonas = New RefuerzoZonasDTO With {
                                          .Izq = New RefuerzoZonaDTO With {.Superior = New Dictionary(Of String, Integer) From {{"#7", 4}}}},
                                      .ReferenciaPlano = New RefuerzoReferenciaPlanoVigaDTO With {.Rotulo = "V-L", .Plano = "E205170RV2"}}
        }
        dto.Columnas = New List(Of RefuerzoColumnaDTO)
        Dim p = ProyectoConFrame("P01", "B1")
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Dim viga = p.Elementos.Vigas.Vigas(0)
        Assert.AreEqual("V-L", viga.NombrePlano, "La viga debe quedar marcada con el rótulo del plano")
        StringAssert.Contains(viga.NombreDisplay, "V-L", "NombreDisplay debe usar NombrePlano")
    End Sub

    <TestMethod>
    Public Sub Aplicar_NoPisaNombrePlanoSiEsNombreEditadoAMano()
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO) From {
            New RefuerzoVigaDTO With {.Story = "P01", .Label = "B1", .MatchQuality = "exacto",
                                      .Zonas = New RefuerzoZonasDTO With {
                                          .Izq = New RefuerzoZonaDTO With {.Superior = New Dictionary(Of String, Integer) From {{"#7", 4}}}},
                                      .ReferenciaPlano = New RefuerzoReferenciaPlanoVigaDTO With {.Rotulo = "V-L"}}
        }
        dto.Columnas = New List(Of RefuerzoColumnaDTO)
        Dim p = ProyectoConFrame("P01", "B1")
        Dim viga = p.Elementos.Vigas.Vigas(0)
        viga.NombrePlano = "Mi nombre"
        viga.NombreManualEditado = True
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Assert.AreEqual("Mi nombre", viga.NombrePlano, "El nombre tipeado por el ingeniero debe preservarse")
    End Sub

    <TestMethod>
    Public Sub Aplicar_PropagaNameLabelDeColumnaSiSigueIgualAETABS()
        ' Columna.Name_Label es lo que el usuario puede renombrar; Name_Elemento es
        ' la etiqueta de ETABS. Si Name_Label coincide con Name_Elemento (no renombrada),
        ' el importador la pone al rótulo del plano ("L4'"). Si ya fue renombrada, no se toca.
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P01", .Label = "C7", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {
                                             .Barras = New Dictionary(Of String, Integer) From {{"#7", 6}}},
                                         .ReferenciaPlano = New RefuerzoReferenciaPlanoColumnaDTO With {.Columna = "L4'"}}
        }
        Dim p = ProyectoConColumna("P01", "C7", 0.6, 0.7)
        ' Name_Label = Name_Elemento al crearlo (no renombrado)
        p.Elementos.Columnas.Lista_Columnas(0).Name_Label = "C7"
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        Assert.AreEqual("L4'", p.Elementos.Columnas.Lista_Columnas(0).Name_Label)

        ' Caso 2: ya renombrada por el usuario → NO se pisa
        Dim p2 = ProyectoConColumna("P02", "C8", 0.6, 0.7)
        p2.Elementos.Columnas.Lista_Columnas(0).Name_Label = "Col del hall"
        Dim dto2 As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto2.Vigas = New List(Of RefuerzoVigaDTO)
        dto2.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P02", .Label = "C8", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {.Barras = New Dictionary(Of String, Integer) From {{"#7", 6}}},
                                         .ReferenciaPlano = New RefuerzoReferenciaPlanoColumnaDTO With {.Columna = "M3"}}
        }
        Dim res2 = RefuerzoImportService.Emparejar(dto2, p2)
        RefuerzoImportService.Aplicar(res2, New RefuerzoImportOpciones())
        Assert.AreEqual("Col del hall", p2.Elementos.Columnas.Lista_Columnas(0).Name_Label,
                        "El label ya renombrado debe preservarse")
    End Sub

    <TestMethod>
    Public Sub Emparejar_SegundaPasadaPorElevacion_RescataSubnivelARCOSinStoryEnJSON()
        ' Caso real: la columna B3 del plano va de N-5.00 a N+0.00 (un solo entry en JSON),
        ' pero ARCO la tiene partida en dos tramos por subniveles:
        '   P00_(N-0.30)   Zi=-0.30  Zf= 0.00   (match directo por Story|Label con P00_(N-0.30))
        '   N-5.00         Zi=-5.00  Zf=-0.30   (sin Story igual en el JSON)
        ' La segunda pasada por elevación debe rescatar el segundo tramo porque el rango
        ' del plano [-5.00, -0.30] contiene su elevación.
        Dim p As New Proyecto()
        AgregarTramoColumna(p, "P00_(N-0.30)", "B3", -0.3F, 0.0F)
        AgregarTramoColumna(p, "N-5.00", "B3", -5.0F, -0.3F)

        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P00_(N-0.30)", .Label = "B3", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {
                                             .Barras = New Dictionary(Of String, Integer) From {{"#7", 4}, {"#8", 4}},
                                             .TramoPlano = New RefuerzoTramoPlanoColumnaDTO With {.NivelInfM = -5.0, .NivelSupM = 0.0}},
                                         .Bottom = New RefuerzoExtremoColumnaDTO With {
                                             .Barras = New Dictionary(Of String, Integer) From {{"#7", 4}, {"#8", 4}},
                                             .TramoPlano = New RefuerzoTramoPlanoColumnaDTO With {.NivelInfM = -5.0, .NivelSupM = 0.0}}}
        }

        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Assert.AreEqual(2, res.Columnas.Count, "deben aparecer dos filas: Story|Label + Elevación")

        Dim porStoryLabel = res.Columnas.First(Function(c) c.MatchTipo = "Story|Label")
        Assert.AreEqual("P00_(N-0.30)", porStoryLabel.Dto.Story)

        Dim porElev = res.Columnas.First(Function(c) c.MatchTipo = "Elevacion")
        Assert.AreEqual("B3", porElev.Dto.Label, "mismo label, Story distinto")
        Assert.AreEqual(AccionImport.Importar, porElev.Accion)

        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        For Each t In p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas
            Assert.AreEqual(4, t.Refuerzo_Col_Top.Barras_7, $"el subnivel {t.Piso} debe recibir #7=4")
            Assert.AreEqual(4, t.Refuerzo_Col_Top.Barras_8, $"el subnivel {t.Piso} debe recibir #8=4")
        Next

        Assert.AreEqual(0, res.ColumnasEnARCOSinJSON.Count, "ningún subnivel debe quedar sin JSON tras el rescate")
    End Sub

    <TestMethod>
    Public Sub Emparejar_PorElevacion_AmbiguedadQuedaEnRevisar()
        ' Si dos entries del plano (misma etiqueta) cubren la misma elevación del subnivel ARCO,
        ' no se puede decidir solo → acción Revisar para que el ingeniero confirme.
        Dim p As New Proyecto()
        AgregarTramoColumna(p, "N-5.00", "B3", -5.0F, -0.3F)
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "SA", .Label = "B3", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {.Barras = New Dictionary(Of String, Integer) From {{"#7", 2}},
                                                                                     .TramoPlano = New RefuerzoTramoPlanoColumnaDTO With {.NivelInfM = -5.0, .NivelSupM = 0.0}}},
            New RefuerzoColumnaDTO With {.Story = "SB", .Label = "B3", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {.Barras = New Dictionary(Of String, Integer) From {{"#8", 2}},
                                                                                     .TramoPlano = New RefuerzoTramoPlanoColumnaDTO With {.NivelInfM = -6.0, .NivelSupM = 0.0}}}
        }
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Dim porElev = res.Columnas.Where(Function(c) c.MatchTipo = "Elevacion").ToList()
        Assert.AreEqual(1, porElev.Count)
        Assert.AreEqual(AccionImport.Revisar, porElev(0).Accion)
        StringAssert.Contains(porElev(0).Motivo, "ambigüedad por elevación")
    End Sub

    <TestMethod>
    Public Sub Aplicar_ConProyecto_CorreDerivadosDeRefuerzoPorTramo()
        ' Al pasar el Proyecto a Aplicar, el servicio debe correr lo mismo que haría
        ' Button1_Click del formulario: As_Col_*, Cuantia_*, Cantidad_Barras_*,
        ' Lista_Detalles_Refuerzo_* (distribución de barras por DistribuirBarrasConEsquinas),
        ' Ash_Col_*, Barra_Long_Min. Así el ingeniero no tiene que ir columna por columna.
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P01", .Label = "C1", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {.Barras = New Dictionary(Of String, Integer) From {{"#7", 4}}},
                                         .Bottom = New RefuerzoExtremoColumnaDTO With {.Barras = New Dictionary(Of String, Integer) From {{"#7", 4}}},
                                         .Estribos = New RefuerzoEstribosColumnaDTO With {.Barra = "#3", .RamasLargo = 3, .RamasCorto = 3,
                                                                                           .SepZonaConfinadaM = 0.1, .SepZonaNoConfinadaM = 0.2,
                                                                                           .NumEstribosZC = 10}}
        }
        Dim p = ProyectoConColumna("P01", "C1", 0.4, 0.6)
        p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas(0).fc = 28

        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Dim st = RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones(), p)
        Dim t = p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas(0)

        ' Derivados básicos
        Assert.AreEqual(4, t.Cantidad_Barras_Top, "4 barras #7 en el Top")
        Assert.AreEqual(4, t.Cantidad_Barras_Bottom)
        Assert.AreEqual(4 * 387.1, CDbl(t.As_Col_Top), 0.5, "As = 4 × 387.1 mm²")
        Assert.IsTrue(t.Cuantia_Col_Top > 0)
        Assert.AreEqual(4, t.Lista_Detalles_Refuerzo_Top.Count, "cada barra tiene su posición distribuida en el perímetro")
        Assert.AreEqual(4, t.Lista_Detalles_Refuerzo_Bottom.Count)
        Assert.AreEqual("#7", t.Barra_Long_Min)

        ' Estribos: con #3 y 3 ramas, Ash_Col_Largo = 3 × 71.0 = 213 mm²
        Assert.AreEqual(3 * 71.0, CDbl(t.Ash_Col_Largo), 0.5)

        ' Sin combinaciones de diseño: igual se "recalcula" la columna (cortante,
        ' confinamiento, envolvente, ALR) y se cuenta como ColumnasRecalculadas, pero
        ' el DI queda en F_Interaccion=0 porque Bresler necesita combos. El aviso
        ' explica al ingeniero qué falta.
        Assert.AreEqual(1, st.ColumnasRecalculadas)
        StringAssert.Contains(st.AvisoRecalculo, "combinaciones de diseño",
                               "el aviso debe mencionar que faltan combinaciones")
    End Sub

    <TestMethod>
    Public Sub Aplicar_SinProyecto_SoloEscribeRefuerzoYNoRecalcula()
        ' Compatibilidad: la sobrecarga Aplicar(resultado, opciones) sin proyecto NO
        ' corre el recálculo por columna (no tiene acceso a Lista_Combinaciones_Design
        ' ni a ColumnaService.RecalcularColumnaCompleta sin el contexto). Pero los
        ' derivados por tramo SÍ corren — son locales al tramo y no necesitan proyecto.
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO)
        dto.Columnas = New List(Of RefuerzoColumnaDTO) From {
            New RefuerzoColumnaDTO With {.Story = "P01", .Label = "C1", .MatchQuality = "exacto",
                                         .Top = New RefuerzoExtremoColumnaDTO With {.Barras = New Dictionary(Of String, Integer) From {{"#7", 4}}}}
        }
        Dim p = ProyectoConColumna("P01", "C1", 0.4, 0.6)
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Dim st = RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())   ' sin proyecto
        Dim t = p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas(0)
        Assert.AreEqual(4, t.Refuerzo_Col_Top.Barras_7)
        Assert.AreEqual(4, t.Lista_Detalles_Refuerzo_Top.Count, "los derivados corren siempre")
        Assert.AreEqual(0, st.ColumnasRecalculadas, "sin proyecto no se recalcula la columna completa")
        Assert.AreEqual("", st.AvisoRecalculo, "sin proyecto, el aviso queda vacío")
    End Sub

    <TestMethod>
    Public Sub Aplicar_SoloLlenarVacios_PreservaCeldasOcupadas()
        Dim dto As New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0"}
        dto.Vigas = New List(Of RefuerzoVigaDTO) From {
            New RefuerzoVigaDTO With {.Story = "P01", .Label = "B1", .MatchQuality = "exacto",
                                      .Zonas = New RefuerzoZonasDTO With {
                                          .Izq = New RefuerzoZonaDTO With {.Superior = New Dictionary(Of String, Integer) From {{"#7", 4}}}}}
        }
        dto.Columnas = New List(Of RefuerzoColumnaDTO)
        Dim p = ProyectoConFrame("P01", "B1")
        ' Pre-cargamos una barra: el modo "solo llenar vacíos" no la debe tocar.
        Dim frame = p.Elementos.Vigas.Vigas(0).Frames(0)
        frame.RefuerzoSuperior.Add(New cRefuerzoTramo With {.Frame = "B1", .Posicion = PosicionTramoViga.Izquierda,
                                                             .Barras = New Dictionary(Of String, Integer) From {{"#7", 2}}})
        frame.Ref_Modificado = True

        Dim res = RefuerzoImportService.Emparejar(dto, p)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones With {.SobrescribirConValor = False})
        Dim barras = frame.RefuerzoSuperior(0).Barras
        Assert.AreEqual(2, barras("#7"), "la celda ya tenía valor, no se sobrescribe")
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Cotas desde el JSON y completar con el tramo vecino (caso I2, San Fernando)
    ' ─────────────────────────────────────────────────────────────────────

    Private Shared Function Extremo(inf As Double, sup As Double, ParamArray barras() As Object) As RefuerzoExtremoColumnaDTO
        Dim d As Dictionary(Of String, Integer) = Nothing
        If barras.Length > 0 Then
            d = New Dictionary(Of String, Integer)
            For i = 0 To barras.Length - 1 Step 2
                d(CStr(barras(i))) = CInt(barras(i + 1))
            Next
        End If
        Return New RefuerzoExtremoColumnaDTO With {.Barras = d, .Confianza = "alta",
            .TramoPlano = New RefuerzoTramoPlanoColumnaDTO With {.NivelInfM = inf, .NivelSupM = sup}}
    End Function

    Private Shared Function Estribos(largo As Integer, corto As Integer) As RefuerzoEstribosColumnaDTO
        Return New RefuerzoEstribosColumnaDTO With {.Barra = "#3", .RamasLargo = largo, .RamasCorto = corto, .SepZonaConfinadaM = 0.09}
    End Function

    Private Shared Function DtoSanFernando(ParamArray columnas() As RefuerzoColumnaDTO) As RefuerzoImportRootDTO
        Dim niveles = New Dictionary(Of String, Double) From {{"Base_(N-4.00)", -4.0}, {"P00_(N-0.30)", -0.3}, {"P01_(N+0.00)", 0.0},
                                                             {"P02_(N+4.30)", 4.3}, {"P03_(N+8.30)", 8.3}}
        Return New RefuerzoImportRootDTO With {.Esquema = "arco-refuerzo/1.0", .Vigas = New List(Of RefuerzoVigaDTO),
            .Columnas = columnas.ToList(),
            .ModeloOrigen = New RefuerzoModeloOrigenDTO With {
                .Pisos = niveles.Select(Function(kv) New RefuerzoPisoDTO With {.Story = kv.Key, .NivelM = kv.Value}).ToList()}}
    End Function

    ''' <summary>Como queda un proyecto real importado de ETABS: sin Coordenadas ni Joints.</summary>
    Private Shared Function ProyectoI2(ParamArray pisos() As String) As Proyecto
        Dim p As New Proyecto()
        Dim col As New Columna With {.Name_Elemento = "C51", .Name_Label = "C51"}
        For Each piso In pisos
            col.Lista_Tramos_Columnas.Add(New Tramo_Columna With {.Name_Elemento = "C51", .Piso = piso, .B_Plano = 0.45, .H_Plano = 1.0})
        Next
        p.Elementos.Columnas.Lista_Columnas.Add(col)
        Return p
    End Function

    Private Shared Function Tramo(p As Proyecto, piso As String) As Tramo_Columna
        Return p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas.First(Function(t) t.Piso = piso)
    End Function

    Private Shared Sub VerificarBarras(r As Tramo_Columna.Refuerzo_Longitudinal, n6 As Integer, n8 As Integer, msg As String)
        Assert.AreEqual(n6, r.Barras_6, msg & " #6")
        Assert.AreEqual(n8, r.Barras_8, msg & " #8")
    End Sub

    Private Shared ReadOnly PisosI2 As String() = {"P02_(N+4.30)", "P01_(N+0.00)", "P00_(N-0.30)"}

    <TestMethod>
    Public Sub Columna_PorElevacion_UsaCotasDelJson_YRespetaElEmpalmeDelPlano()
        ' El plano empalma en -1.90; P00 y P01 no vienen como Story en el JSON y el tramo
        ' de ARCO NO trae Coordenadas (así es en todos los proyectos reales).
        Dim dto = DtoSanFernando(
            New RefuerzoColumnaDTO With {.Story = "SOTANO", .Label = "C51", .MatchQuality = "exacto", .Confianza = "alta",
                .Bottom = Extremo(-4.0, -1.9, "#8", 16), .Top = Extremo(-1.9, 0.0, "#6", 12, "#8", 4), .Estribos = Estribos(3, 7)},
            New RefuerzoColumnaDTO With {.Story = "P02_(N+4.30)", .Label = "C51", .MatchQuality = "exacto", .Confianza = "alta",
                .Bottom = Extremo(0.0, 4.3, "#6", 10), .Top = Extremo(0.0, 4.3, "#6", 10), .Estribos = Estribos(3, 7)})
        Dim p = ProyectoI2(PisosI2)
        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Assert.AreEqual(2, res.Columnas.Where(Function(c) c.MatchTipo = "Elevacion").Count())
        Assert.AreEqual(0, res.ColumnasEnARCOSinJSON.Count)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        VerificarBarras(Tramo(p, "P00_(N-0.30)").Refuerzo_Col_Bottom, 0, 16, "P00 Bottom (plano -4.00 a -1.90)")
        VerificarBarras(Tramo(p, "P00_(N-0.30)").Refuerzo_Col_Top, 12, 4, "P00 Top (plano -1.90 a 0.00)")
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Bottom, 12, 4, "P01 Bottom: no debe tomar el tramo que arranca en 0.00")
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Top, 12, 4, "P01 Top")
        Assert.AreEqual(7, Tramo(p, "P01_(N+0.00)").Num_Ramas_Corto)
    End Sub

    <TestMethod>
    Public Sub Columna_PorElevacion_MismoTramoDelPlanoRepetido_NoEsAmbiguo()
        Dim dto = DtoSanFernando(
            New RefuerzoColumnaDTO With {.Story = "X1", .Label = "C51", .MatchQuality = "dividido", .Confianza = "alta",
                .Bottom = Extremo(-4.0, 0.0, "#8", 16), .Top = Extremo(-4.0, 0.0, "#8", 16)},
            New RefuerzoColumnaDTO With {.Story = "X2", .Label = "C51", .MatchQuality = "dividido", .Confianza = "alta",
                .Bottom = Extremo(-4.0, 0.0, "#8", 16), .Top = Extremo(-4.0, 0.0, "#8", 16)})
        Dim res = RefuerzoImportService.Emparejar(dto, ProyectoI2("P01_(N+0.00)"))
        Assert.AreEqual(AccionImport.Importar, res.Columnas.Single(Function(c) c.MatchTipo = "Elevacion").Accion)
    End Sub

    Private Shared Function DtoI2BarrasNoLeidas() As RefuerzoImportRootDTO
        ' E-01_Refuerzo_ARCO.json antes del 2026-12-10: el tramo -1.90 a 0.00 vino sin barras.
        Return DtoSanFernando(
            New RefuerzoColumnaDTO With {.Story = "P00_(N-0.30)", .Label = "C51", .MatchQuality = "compuesto", .Confianza = "baja",
                .Bottom = Extremo(-4.0, -1.9, "#8", 16), .Top = Extremo(-1.9, 0.0), .Estribos = Estribos(3, 7)},
            New RefuerzoColumnaDTO With {.Story = "P01_(N+0.00)", .Label = "C51", .MatchQuality = "dividido", .Confianza = "baja",
                .Bottom = Extremo(-1.9, 0.0), .Top = Extremo(-1.9, 0.0),
                .Estribos = New RefuerzoEstribosColumnaDTO With {.Barra = "#3"}},
            New RefuerzoColumnaDTO With {.Story = "P02_(N+4.30)", .Label = "C51", .MatchQuality = "exacto", .Confianza = "alta",
                .Bottom = Extremo(0.0, 4.3, "#6", 12, "#8", 4), .Top = Extremo(0.0, 4.3, "#6", 12, "#8", 4), .Estribos = Estribos(5, 5)})
    End Function

    <TestMethod>
    Public Sub Columna_BarrasNoLeidas_TomaLasDeArriba_YRamasDeAbajo()
        Dim p = ProyectoI2(PisosI2)
        Dim res = RefuerzoImportService.Emparejar(DtoI2BarrasNoLeidas(), p)
        Dim st = RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones With {.IncluirConfianzaBaja = True})
        VerificarBarras(Tramo(p, "P00_(N-0.30)").Refuerzo_Col_Bottom, 0, 16, "P00 Bottom leído: no se toca")
        VerificarBarras(Tramo(p, "P00_(N-0.30)").Refuerzo_Col_Top, 12, 4, "P00 Top")
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Bottom, 12, 4, "P01 Bottom")
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Top, 12, 4, "P01 Top")
        Assert.AreEqual(3, Tramo(p, "P01_(N+0.00)").Num_Ramas_Largo, "ramas del tramo de ABAJO (3/7), no del de arriba (5/5)")
        Assert.AreEqual(2, st.TramosCompletados)
        Assert.AreEqual(0, st.TramosSinBarras.Count)
        StringAssert.Contains(res.Columnas.First(Function(c) c.Clave.StartsWith("P01")).OrigenCompletado, "P02_(N+4.30)")
    End Sub

    <TestMethod>
    Public Sub Columna_CompletarDesactivado_DejaVacio_YLoReporta()
        Dim p = ProyectoI2(PisosI2)
        Dim res = RefuerzoImportService.Emparejar(DtoI2BarrasNoLeidas(), p)
        Dim st = RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones With {.IncluirConfianzaBaja = True, .CompletarConVecino = False})
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Top, 0, 0, "P01 Top")
        Assert.AreEqual(2, st.TramosSinBarras.Count, "P00 (Top) y P01 quedan sin barras y se reportan")
    End Sub

    <TestMethod>
    Public Sub Columna_ConfianzaBaja_SeExcluyeConMotivoVisible()
        Dim res = RefuerzoImportService.Emparejar(DtoI2BarrasNoLeidas(), ProyectoI2(PisosI2))
        Dim p01 = res.Columnas.First(Function(c) c.Clave.StartsWith("P01"))
        Assert.AreEqual("confianza baja", RefuerzoImportService.MotivoExclusion(p01, New RefuerzoImportOpciones()))
        Assert.AreEqual("", RefuerzoImportService.MotivoExclusion(p01, New RefuerzoImportOpciones With {.IncluirConfianzaBaja = True}))
    End Sub

    <TestMethod>
    Public Sub FormImportarColumnas_PorDefecto_LlenaLosTramosDeConfianzaBaja()
        ' Sin tocar ninguna casilla, I2 debe quedar con refuerzo en todos los pisos.
        Dim p = ProyectoI2(PisosI2)
        Dim res = RefuerzoImportService.Emparejar(DtoI2BarrasNoLeidas(), p)
        Using frm As New Form_02_ImportarRefuerzo(p, res, "x.json")
            Dim leer = GetType(Form_02_ImportarRefuerzo).GetMethod("LeerOpciones", Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance)
            Dim st = RefuerzoImportService.Aplicar(res, CType(leer.Invoke(frm, Nothing), RefuerzoImportOpciones))
            Assert.AreEqual(0, st.TramosSinBarras.Count, String.Join("; ", st.TramosSinBarras))
        End Using
    End Sub

    <TestMethod>
    Public Sub Columna_TramoFueraDelPlano_SoloSeCompletaSiQuedaEntreDosConDato()
        Dim fila = Function(story As String, inf As Double, sup As Double)
                       Return New RefuerzoColumnaDTO With {.Story = story, .Label = "C51", .MatchQuality = "exacto", .Confianza = "alta",
                           .Bottom = Extremo(inf, sup, "#8", 16), .Top = Extremo(inf, sup, "#8", 16), .Estribos = Estribos(3, 7)}
                   End Function
        ' Hueco en P01, entre P00 y P02 → se completa.
        Dim p = ProyectoI2(PisosI2)
        Dim res = RefuerzoImportService.Emparejar(DtoSanFernando(fila("P00_(N-0.30)", -4.0, -0.3), fila("P02_(N+4.30)", 0.0, 4.3)), p)
        Assert.AreEqual("Vecino", res.Columnas.Single(Function(c) c.Clave.StartsWith("P01")).MatchTipo)
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones())
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Bottom, 0, 16, "P01")
        ' El plano arranca en P02 → no se extrapola hacia la cimentación; queda reportado.
        Dim res2 = RefuerzoImportService.Emparejar(DtoSanFernando(fila("P02_(N+4.30)", 0.0, 4.3)), ProyectoI2(PisosI2))
        Assert.AreEqual(2, res2.ColumnasEnARCOSinJSON.Count)
    End Sub

    <TestMethod>
    Public Sub Columna_Sobrescribir_ReemplazaElArmadoCompleto_EnTodosLosPisos()
        Dim p = ProyectoI2(PisosI2)
        For Each t In p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas
            t.Refuerzo_Col_Top.Barras_5 = 20 : t.Refuerzo_Col_Bottom.Barras_5 = 20
        Next
        Dim res = RefuerzoImportService.Emparejar(DtoI2BarrasNoLeidas(), p)
        ' Solo vacíos: no mezcla calibres nuevos dentro de un armado que ya existe.
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones With {.IncluirConfianzaBaja = True})
        VerificarBarras(Tramo(p, "P01_(N+0.00)").Refuerzo_Col_Top, 0, 0, "solo vacíos no mezcla")
        ' Sobrescribir: reemplaza el armado y llega a todos los pisos, no solo al primero.
        p.Elementos.Columnas.Lista_Columnas(0).Ref_Modificado = False
        RefuerzoImportService.Aplicar(res, New RefuerzoImportOpciones With {.IncluirConfianzaBaja = True, .SobrescribirConValor = True})
        For Each t In p.Elementos.Columnas.Lista_Columnas(0).Lista_Tramos_Columnas
            VerificarBarras(t.Refuerzo_Col_Top, 12, 4, t.Piso)
            Assert.AreEqual(0, t.Refuerzo_Col_Top.Barras_5, t.Piso & ": el armado viejo debe desaparecer")
        Next
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Serialización: campos nuevos en .esm
    ' ─────────────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Serializar_CamposNuevosDeTrazabilidad_Roundtrip()
        Dim p As New Proyecto()
        Dim v As New cViga
        Dim f As New cFrame With {.Story = "P01", .ObjectLabel = "B1",
                                   .Ref_Modificado = True, .MatchQuality = "exacto",
                                   .Confianza = "alta", .NombrePlano_Rotulo = "V-L"}
        If v.Frames Is Nothing Then v.Frames = New List(Of cFrame)
        v.Frames.Add(f)
        p.Elementos.Vigas.Vigas.Add(v)
        Dim col As New Columna With {.Name_Elemento = "C1", .NombrePlano_Columna = "L4'",
                                     .MatchQuality = "dividido", .Confianza = "media"}
        p.Elementos.Columnas.Lista_Columnas.Add(col)

        Dim bf As New Runtime.Serialization.Formatters.Binary.BinaryFormatter()
        Dim buf As New MemoryStream()
#Disable Warning SYSLIB0011
        bf.Serialize(buf, p)
        buf.Position = 0
        Dim p2 = CType(bf.Deserialize(buf), Proyecto)
#Enable Warning SYSLIB0011

        Dim f2 = p2.Elementos.Vigas.Vigas(0).Frames(0)
        Assert.AreEqual("exacto", f2.MatchQuality)
        Assert.AreEqual("alta", f2.Confianza)
        Assert.AreEqual("V-L", f2.NombrePlano_Rotulo)
        Assert.IsTrue(f2.Ref_Modificado)
        Dim c2 = p2.Elementos.Columnas.Lista_Columnas(0)
        Assert.AreEqual("L4'", c2.NombrePlano_Columna)
        Assert.AreEqual("dividido", c2.MatchQuality)
        Assert.AreEqual("media", c2.Confianza)
    End Sub

    <TestMethod>
    Public Sub ExportarExcel_ProduceArchivoConLasCuatroHojas()
        Dim dto = LeerFixture("E-05")
        Dim p As New Proyecto()
        ' Agregamos un frame y un tramo para que emparejen algunos elementos del JSON.
        Dim v As New cViga
        If v.Frames Is Nothing Then v.Frames = New List(Of cFrame)
        ' Tomamos la primera viga del JSON como anzuelo.
        Dim vjs = dto.Vigas.First()
        v.Frames.Add(New cFrame With {.Story = vjs.Story, .ObjectLabel = vjs.Label})
        p.Elementos.Vigas.Vigas.Add(v)

        Dim res = RefuerzoImportService.Emparejar(dto, p)
        Dim ruta As String = Path.Combine(Path.GetTempPath(), "arco_rfimp_" & Guid.NewGuid().ToString("N") & ".xlsx")
        Try
            RefuerzoImportExcelService.Exportar(res, "E-05_Refuerzo_ARCO.json", ruta)
            Assert.IsTrue(File.Exists(ruta))
            Using wb As New ClosedXML.Excel.XLWorkbook(ruta)
                Assert.IsNotNull(wb.Worksheet("Resumen"))
                Assert.IsNotNull(wb.Worksheet("Vigas"))
                Assert.IsNotNull(wb.Worksheet("Columnas"))
                Assert.IsNotNull(wb.Worksheet("No_Emparejados"))
                ' La hoja Vigas debe tener al menos los 70 registros del JSON + encabezado.
                Assert.IsTrue(wb.Worksheet("Vigas").LastRowUsed().RowNumber() >= dto.Vigas.Count,
                              "Deben aparecer todas las vigas del JSON en el informe")
            End Using
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

    <TestMethod>
    Public Sub YaTieneRefuerzoNoDefault_DetectaBarrasYTransversalCustom()
        ' La heurística que corre OnDeserialized en cFrame marca Ref_Modificado si el frame
        ' ya trae refuerzo capturado. Se prueba el método directamente porque el orden de
        ' deserialización de BinaryFormatter (padre vs hijos) no siempre garantiza que la
        ' lista esté poblada en OnDeserialized del contenedor — la heurística real corre
        ' también al abrir la UI y al calcular, no solo en el callback.
        Dim fVacio As New cFrame With {.Story = "P01", .ObjectLabel = "B1"}
        Assert.IsFalse(fVacio.YaTieneRefuerzoNoDefault(), "frame recién creado no tiene refuerzo")

        Dim fConBarras As New cFrame With {.Story = "P01", .ObjectLabel = "B1"}
        fConBarras.RefuerzoSuperior.Add(New cRefuerzoTramo With {.Frame = "B1", .Posicion = PosicionTramoViga.Izquierda,
                                                                  .Barras = New Dictionary(Of String, Integer) From {{"#7", 3}}})
        Assert.IsTrue(fConBarras.YaTieneRefuerzoNoDefault(), "frame con #7=3 tiene refuerzo")

        Dim fConTransversalCustom As New cFrame With {.Story = "P01", .ObjectLabel = "B1"}
        fConTransversalCustom.RefuerzoTransversal.Add(New cRefuerzoTransversalZona With {.Posicion = PosicionTramoViga.Centro,
                                                                                          .NumEstribos = 15, .NumeroBarra = 3,
                                                                                          .CantEstribos = 2, .Separacion = 0.1})
        Assert.IsTrue(fConTransversalCustom.YaTieneRefuerzoNoDefault(), "NumEstribos ≠ 10 cuenta como refuerzo no-default")

        Dim fConTransversalDefault As New cFrame With {.Story = "P01", .ObjectLabel = "B1"}
        fConTransversalDefault.RefuerzoTransversal.Add(New cRefuerzoTransversalZona With {.Posicion = PosicionTramoViga.Centro,
                                                                                           .NumEstribos = 10, .NumeroBarra = 3,
                                                                                           .CantEstribos = 2, .Separacion = 0.1})
        Assert.IsFalse(fConTransversalDefault.YaTieneRefuerzoNoDefault(), "Transversal en default no cuenta")
    End Sub

End Class
