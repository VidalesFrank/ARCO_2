Imports System.Collections.Generic
Imports System.IO
Imports System.IO.Compression
Imports System.Text.RegularExpressions
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Informe de Estado del Proyecto (muros): datos, redacción, gráficos y documento.
''' El formato sale de la plantilla de la empresa (PlantillaInformeEstadoMuros.docx);
''' ARCO pone los textos, los gráficos y las casillas.
''' </summary>
<TestClass>
Public Class InformeEstadoMurosTests

    ' Muro de 4 pisos de 3 m; twPorPiso define el espesor de planos de cada piso (de abajo hacia arriba).
    Private Shared Function MuroDe(nombre As String, dir As eDireccion, prot As Boolean,
                                   alrG As Single, alrD As Single, porc As Single,
                                   ParamArray twPorPiso As Single()) As Muro
        Dim m As New Muro With {.Name = nombre, .Label = nombre, .Direccion = dir, .ALR_G = alrG, .ALR_D = alrD,
                                .TipoMuro = If(prot, eTipoMuro.Protagonico, eTipoMuro.Complemento), .Porc_Vs = porc,
                                .Lw = 4, .tw = twPorPiso(0), .Lista_Secciones = New List(Of SeccionMuro)}
        For i = 0 To twPorPiso.Length - 1
            m.Lista_Secciones.Add(New SeccionMuro With {.Name = nombre, .Piso = "P" & (i + 1),
                .Coor_Z_Bot = i * 3, .Coor_Z_Top = (i + 1) * 3, .Lw_Planos = 4, .tw_Planos = twPorPiso(i), .fc = 28, .Vu = 500})
        Next
        Return m
    End Function

    Private Shared Function Deriva(piso As String, z As Double, v As Double) As DerivaInforme
        Return New DerivaInforme With {.Piso = piso, .Z = z, .Deriva = v}
    End Function

    Private Shared Function DatosBase() As DatosInformeEstado
        Dim d As New DatosInformeEstado With {.NMuros = 4, .NMurosX = 2, .NMurosY = 2, .NPisos = 4, .AreaPlanta = 400,
                                              .DensidadX = 0.02, .DensidadY = 0.025, .IMX = 0.005, .IMY = 0.00625,
                                              .NProtX = 1, .NProtY = 1, .PctVProtX = 0.6, .PctVProtY = 0.55, .FactorForma = 2.94}
        d.ALR.Add(New MuroALRInforme With {.Label = "MX1", .Direccion = eDireccion.X, .Protagonico = True, .ALR_G = 0.12, .ALR_D = 0.18})
        d.ALR.Add(New MuroALRInforme With {.Label = "MX2", .Direccion = eDireccion.X, .Protagonico = False, .ALR_G = 0.25, .ALR_D = 0.4})
        d.ALR.Add(New MuroALRInforme With {.Label = "MY1", .Direccion = eDireccion.Y, .Protagonico = True, .ALR_G = 0.1, .ALR_D = 0.15})
        Return d
    End Function

    ' ── Datos ────────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Espesores_DetectaReduccionesYToleraRedondeo()
        Dim g = New List(Of Muro) From {
            MuroDe("M1", eDireccion.X, True, 0.1F, 0.2F, 0.5F, 0.2F, 0.2F, 0.1500001F, 0.1F),
            MuroDe("M2", eDireccion.X, True, 0.1F, 0.2F, 0.3F, 0.2F, 0.2F, 0.2F, 0.15F)}
        Dim pisos = MurosAlturaService.Pisos(g)
        Dim e = InformeEstadoMurosDatos.EspesoresDe(g, eDireccion.X, True, pisos)
        Assert.AreEqual(0.2, e.TwBase, 0.0001)
        Assert.AreEqual(2, e.Patrones.Count, "cada muro tiene su variación; 0.15 y 0.1500001 son el mismo espesor")
        Dim texto = InformeEstadoMurosRedaccion.DescribirGrupo(e)
        StringAssert.Contains(texto, "1 tiene 0,20 m en la base y 0,15 m desde el piso P3 y 0,10 m desde el piso P4")
        StringAssert.Contains(texto, "1 tiene 0,20 m en la base y 0,15 m desde el piso P4")
    End Sub

    <TestMethod>
    Public Sub Recopilar_LeeMurosYDerivasDelMenuSinCopiarXEnY()
        Dim p As New Proyecto()
        p.Info.Area = 400
        p.Elementos.Muros.Lista_Muros.Add(MuroDe("MX1", eDireccion.X, True, 0.1F, 0.2F, 0.6F, 0.2F, 0.2F, 0.2F, 0.2F))
        p.Elementos.Muros.Lista_Muros.Add(MuroDe("MY1", eDireccion.Y, True, 0.1F, 0.15F, 0.6F, 0.2F, 0.2F, 0.2F, 0.2F))
        p.ResultadosGlobales.DerivasX.Add(New cDeriva With {.Piso = New cPiso With {.Nombre = "P4", .CoorZ = 12}, .Deriva = 0.004F})
        p.ResultadosGlobales.DerivasY.Add(New cDeriva With {.Piso = New cPiso With {.Nombre = "P4", .CoorZ = 12}, .Deriva = 0.009F})

        Dim d = InformeEstadoMurosDatos.Recopilar(p)
        Assert.AreEqual(4, d.NPisos, "los pisos salen de los muros, no de Info.NPisos")
        Assert.AreEqual(12.0, d.AlturaMax, 0.001)
        Assert.AreEqual(0.009, d.DerivasY.Single().Deriva, 0.00001, "antes la curva Y era copia de la X")
        Assert.AreEqual(0.004, d.DerivasX.Single().Deriva, 0.00001)
        Assert.AreEqual(2, d.ALR.Count)
        Assert.AreEqual(2, d.EspesorPorMuro.Count)
        Assert.AreEqual(4, d.EspesorPorMuro(0).PisosPorTw(0.2))
    End Sub

    ' ── Redacción ────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Densidad_SinAreaLoDice_YNoInventaVeredicto()
        Dim d = DatosBase()
        d.AreaPlanta = 0
        Dim s = InformeEstadoMurosRedaccion.Densidad(d)
        Assert.AreEqual(VerificacionInforme.SinDato, s.Verificacion)
        StringAssert.Contains(s.Texto, "área en planta")

        d.AreaPlanta = 400
        s = InformeEstadoMurosRedaccion.Densidad(d)
        Assert.AreEqual(VerificacionInforme.Informativo, s.Verificacion, "la empresa no fijó un umbral de densidad")
        StringAssert.Contains(s.Resultado, "2,00 %")
    End Sub

    <TestMethod>
    Public Sub Derivas_CumpleSinFisurar_PeroFisuradaNo_RecomiendaRigidizar()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P4", 12, 0.008)) : d.DerivasY.Add(Deriva("P3", 9, 0.006))
        d.DerivasCrX.Add(Deriva("P4", 12, 0.016))   ' × 0.7 = 1.12 % > 1 %
        Dim s = InformeEstadoMurosRedaccion.Derivas(d)
        Assert.AreEqual(VerificacionInforme.NoCumple, s.Verificacion)
        StringAssert.Contains(s.Texto, "0,80 % en X (piso P4)")
        StringAssert.Contains(s.Texto, "1,12 % en X")
        StringAssert.Contains(s.Texto, "rigidizar")
    End Sub

    <TestMethod>
    Public Sub Derivas_SinDireccionY_NoAfirmaQueCumple()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P4", 12, 0.005))
        Dim s = InformeEstadoMurosRedaccion.Derivas(d)
        Assert.AreEqual(VerificacionInforme.SinDato, s.Verificacion)
        StringAssert.Contains(s.Texto, "dirección Y")
    End Sub

    <TestMethod>
    Public Sub Derivas_SinDatos()
        Dim s = InformeEstadoMurosRedaccion.Derivas(DatosBase())
        Assert.AreEqual(VerificacionInforme.SinDato, s.Verificacion)
        StringAssert.Contains(s.Texto, "No hay derivas")
    End Sub

    <TestMethod>
    Public Sub ALR_ProtagonicosCumplen_ListaNoProtagonicosSobreElLimite()
        Dim s = InformeEstadoMurosRedaccion.ALR(DatosBase())
        Assert.AreEqual(VerificacionInforme.Cumple, s.Verificacion, "solo los protagónicos deciden")
        StringAssert.Contains(s.Texto, "18,0 %")
        StringAssert.Contains(s.Texto, "MX2 (40 %)")
        StringAssert.Contains(s.Texto, "por debajo del nivel moderado")
    End Sub

    <TestMethod>
    Public Sub ALR_ProtagonicoSobreElLimite_NoCumple()
        Dim d = DatosBase()
        d.ALR(0).ALR_D = 0.38
        Dim s = InformeEstadoMurosRedaccion.ALR(d)
        Assert.AreEqual(VerificacionInforme.NoCumple, s.Verificacion)
        StringAssert.Contains(s.Texto, "protagónicos MX1 (38 %)")
    End Sub

    <TestMethod>
    Public Sub FactorForma_DescribeLaForma_YSinTablaDiceQueNoEvaluoTorsion()
        Dim s = InformeEstadoMurosRedaccion.FactorForma(DatosBase())
        StringAssert.Contains(s.Texto, "2,94")
        StringAssert.Contains(s.Texto, "alargada")
        Assert.IsFalse(s.Texto.Contains("ADVERTENCIA"), "2,94 < 3,5")
        StringAssert.Contains(s.Texto, "La torsión no se evaluó")
        Assert.IsFalse(s.Texto.Contains("probabilidad"), "la torsión no se deduce de la forma")
    End Sub

    <TestMethod>
    Public Sub Recomendaciones_SeArmanDeLosDatos()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P4", 12, 0.005)) : d.DerivasY.Add(Deriva("P4", 12, 0.006))
        Dim l = InformeEstadoMurosRedaccion.Recomendaciones(d)
        Assert.IsTrue(l.Exists(Function(x) x.Contains("cumplen el límite de la NSR-10 en ambas direcciones")))
    End Sub

    ' ── Gráficos ─────────────────────────────────────────────────────────────

    <TestMethod>
    Public Sub Graficos_DevuelvenPngONothingSinDatos()
        Dim d = DatosBase()
        Assert.IsNull(InformeEstadoMurosGraficos.Derivas(d))
        d.DerivasX.Add(Deriva("P1", 3, 0.003)) : d.DerivasX.Add(Deriva("P2", 6, 0.005))
        d.DerivasY.Add(Deriva("P1", 3, 0.004))
        d.EspesorPorMuro.Add(New EspesorMuroInforme With {.Label = "MX1", .Direccion = eDireccion.X, .Protagonico = True, .TwBase = 0.2,
                                                          .PisosPorTw = New Dictionary(Of Double, Integer) From {{0.2, 3}, {0.15, 1}}})
        Dim mx As New MuroInforme With {.Label = "MX1", .Direccion = eDireccion.X, .Protagonico = True, .PorcV = 0.6, .TwBase = 0.2,
                                        .Planta = New System.Drawing.RectangleF(0, 0, 4, 0.2F)}
        Dim my As New MuroInforme With {.Label = "MY1", .Direccion = eDireccion.Y, .Protagonico = False, .PorcV = 0.4, .TwBase = 0.15,
                                        .Planta = New System.Drawing.RectangleF(6, -2, 0.15F, 4)}
        For i = 0 To 3
            mx.Tramos.Add(New TramoMuroInforme With {.Piso = "P" & (i + 1), .ZBot = 3 * i, .ZTop = 3 * (i + 1), .Tw = If(i < 3, 0.2, 0.15)})
            my.Tramos.Add(New TramoMuroInforme With {.Piso = "P" & (i + 1), .ZBot = 3 * i, .ZTop = 3 * (i + 1), .Tw = 0.15})
            d.Pisos.Add(New MurosAlturaService.PisoAltura With {.Nombre = "P" & (i + 1), .ZBot = 3 * i, .ZTop = 3 * (i + 1)})
        Next
        d.Muros.AddRange({mx, my})
        For Each png In {InformeEstadoMurosGraficos.Derivas(d), InformeEstadoMurosGraficos.ALRMuros(d), InformeEstadoMurosGraficos.ALRTodos(d),
                         InformeEstadoMurosGraficos.ALRGrupos(d), InformeEstadoMurosGraficos.EspesoresPorcentaje(d),
                         InformeEstadoMurosGraficos.EspesorAltura(d), InformeEstadoMurosGraficos.Protagonicos(d),
                         InformeEstadoMurosGraficos.PlantaProtagonicos(d), InformeEstadoMurosGraficos.PlantaEspesores(d)}
            Assert.IsNotNull(png)
            Assert.AreEqual(&H89, CInt(png(0)), "firma PNG")
            ' Tamaño físico real: 200 ppp, como mucho el ancho de página.
            Using bmp As New System.Drawing.Bitmap(New MemoryStream(png))
                Assert.AreEqual(InformeEstadoMurosGraficos.DPI, bmp.HorizontalResolution, 0.5F)
                Assert.IsTrue(bmp.Width / bmp.HorizontalResolution * 2.54 <= InformeEstadoMurosGraficos.ANCHO_PAGINA_CM + 0.1)
            End Using
        Next
    End Sub

    <TestMethod>
    Public Sub Derivas_RespetaFlagsDeIncluirElasticaYAgrietada()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P1", 3, 0.003)) : d.DerivasX.Add(Deriva("P2", 6, 0.005))
        d.DerivasY.Add(Deriva("P1", 3, 0.004)) : d.DerivasY.Add(Deriva("P2", 6, 0.006))
        d.DerivasCrX.Add(Deriva("P1", 3, 0.009)) : d.DerivasCrX.Add(Deriva("P2", 6, 0.013))
        d.DerivasCrY.Add(Deriva("P1", 3, 0.008)) : d.DerivasCrY.Add(Deriva("P2", 6, 0.012))

        ' Solo elástico: cracked apagado → el PNG se debe generar sin errores.
        Dim soloE As New cParametrosSismicos With {.IncluirDerivaElastica = True, .IncluirDerivaAgrietada = False}
        Assert.IsNotNull(InformeEstadoMurosGraficos.Derivas(d, soloE))

        ' Solo agrietado: elastic apagado.
        Dim soloA As New cParametrosSismicos With {.IncluirDerivaElastica = False, .IncluirDerivaAgrietada = True}
        Assert.IsNotNull(InformeEstadoMurosGraficos.Derivas(d, soloA))

        ' Ambos apagados y sin T_cr → no hay nada que dibujar.
        Dim ninguno As New cParametrosSismicos With {.IncluirDerivaElastica = False, .IncluirDerivaAgrietada = False}
        Assert.IsNull(InformeEstadoMurosGraficos.Derivas(d, ninguno),
                      "Sin flags y sin T_cr no se debe generar imagen.")
    End Sub

    <TestMethod>
    Public Sub Derivas_IncluyeIndiceRigidezSiHayTcrYAltura()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P1", 3, 0.003)) : d.DerivasX.Add(Deriva("P2", 6, 0.005))
        d.DerivasY.Add(Deriva("P1", 3, 0.004))

        Dim ps As New cParametrosSismicos With {.H = 60, .T_cr_X = 1.5F, .T_cr_Y = 1.3F,
                                                 .IncluirDerivaElastica = True, .IncluirDerivaAgrietada = True}
        Dim png = InformeEstadoMurosGraficos.Derivas(d, ps)
        Assert.IsNotNull(png)
        ' El panel de rigidez hace la figura más alta (10.5 cm vs 9.5 sin él).
        Using bmp As New System.Drawing.Bitmap(New MemoryStream(png))
            Dim altoCm = bmp.Height / bmp.VerticalResolution * 2.54
            Assert.IsTrue(altoCm >= 10.0, $"Con T_cr la figura debe ser más alta; es {altoCm:0.00} cm.")
        End Using

        ' Sin T_cr la figura vuelve al alto base (9.5 cm).
        Dim psSinT As New cParametrosSismicos With {.H = 60,
                                                     .IncluirDerivaElastica = True, .IncluirDerivaAgrietada = True}
        Dim png2 = InformeEstadoMurosGraficos.Derivas(d, psSinT)
        Using bmp As New System.Drawing.Bitmap(New MemoryStream(png2))
            Dim altoCm = bmp.Height / bmp.VerticalResolution * 2.54
            Assert.IsTrue(altoCm < 10.0, $"Sin T_cr la figura no debe incluir panel de rigidez; es {altoCm:0.00} cm.")
        End Using
    End Sub

    <TestMethod>
    Public Sub Densidad_TextoIncluyeIndiceDeMuros()
        Dim d = DatosBase()
        Dim r = InformeEstadoMurosRedaccion.Densidad(d)
        StringAssert.Contains(r.Resultado, "IM = ",
                              "El resultado de Densidad debe mostrar el índice de muros (IM).")
    End Sub

    <TestMethod>
    Public Sub ColorEspesor_EsElMismoEnTodasLasFigurasYOscureceConElEspesor()
        Dim tws = New List(Of Double) From {0.15, 0.2, 0.25}
        Dim c15 = InformeEstadoMurosGraficos.ColorEspesor(0.15, tws), c25 = InformeEstadoMurosGraficos.ColorEspesor(0.25, tws)
        Assert.AreEqual(c15, InformeEstadoMurosGraficos.ColorEspesor(0.15, tws))
        Assert.IsTrue(c25.GetBrightness() < c15.GetBrightness(), "más grueso = más oscuro")
        Assert.AreNotEqual(c15, InformeEstadoMurosGraficos.ColorEspesor(0.2, tws))
    End Sub

    <TestMethod>
    Public Sub Derivas_AvisaSaltoEnElUltimoNivel()
        Dim d = DatosBase()
        For i = 1 To 6 : d.DerivasX.Add(Deriva("P" & i, 3 * i, 0.002 * i)) : Next
        d.DerivasX.Add(Deriva("CT", 21, 0.02))
        d.DerivasY.Add(Deriva("P1", 3, 0.004))
        StringAssert.Contains(InformeEstadoMurosRedaccion.Derivas(d).Texto, "último nivel (CT)")
        d.DerivasX.RemoveAt(d.DerivasX.Count - 1)
        Assert.IsFalse(InformeEstadoMurosRedaccion.Derivas(d).Texto.Contains("último nivel"), "perfil sin salto")
    End Sub

    ' ── Documento completo ───────────────────────────────────────────────────

    <TestMethod>
    Public Sub GenerarInforme_ArmaYRedactaTodasLasSecciones()
        Dim p = Form_00_PaginaPrincipal.proyecto   ' MuroService (plantas) lee este mismo objeto
        Dim agregados = New List(Of Muro) From {
            MuroDe("MX1", eDireccion.X, True, 0.1F, 0.2F, 0.6F, 0.2F, 0.2F, 0.15F, 0.15F),
            MuroDe("MX2", eDireccion.X, False, 0.25F, 0.4F, 0.1F, 0.15F, 0.15F, 0.15F, 0.15F),
            MuroDe("MY1", eDireccion.Y, True, 0.1F, 0.15F, 0.55F, 0.2F, 0.2F, 0.2F, 0.2F)}
        Dim areaPrev = p.Info.Area
        Dim ruta = Path.Combine(Path.GetTempPath(), "ARCO_InformeEstado_" & Guid.NewGuid().ToString("N") & ".docx")
        Try
            p.Elementos.Muros.Lista_Muros.AddRange(agregados)
            p.Info.Area = 400
            p.ResultadosGlobales.DerivasX.Add(New cDeriva With {.Piso = New cPiso With {.Nombre = "P4", .CoorZ = 12}, .Deriva = 0.004F})
            p.ResultadosGlobales.DerivasY.Add(New cDeriva With {.Piso = New cPiso With {.Nombre = "P4", .CoorZ = 12}, .Deriva = 0.006F})

            Dim op As New OpcionesInformeEstadoMuros With {.NombreProyecto = "Prueba", .RevisadoPor = "Revisor Uno" & vbLf & "Revisor Dos"}
            op.InfoRecibida(0).Estado = "Recibido"
            op.InfoRecibida(1).Estado = "Parcial"
            InformeEstadoMurosService.GenerarInforme(p, op, ruta)


            Dim xml As String
            Dim nImagenes As Integer
            Using z = ZipFile.OpenRead(ruta)
                Using r As New StreamReader(z.GetEntry("word/document.xml").Open())
                    xml = r.ReadToEnd()
                End Using
                nImagenes = z.Entries.Where(Function(e) e.FullName.StartsWith("media/")).Count()   ' imágenes nuevas de OpenXml; las de la plantilla están en word/media
            End Using
            Dim texto = Regex.Replace(Regex.Replace(xml, "<w:br/>", vbLf), "<[^>]+>", "").Replace(ChrW(160), " "c)
            For Each t In {"Prueba", "0,35 %", "0,20 %", "0,60 % en Y (piso P4)", "MX2 (40 %)",
                           "0,20 m en la base y 0,15 m desde el piso P3", "Revisor Uno", "Parcial.",
                           "De acuerdo con el análisis preliminar"}
                StringAssert.Contains(texto, t)
            Next
            Assert.IsFalse(Regex.IsMatch(texto, "\{[A-Za-z0-9_]+\}"), "no deben quedar marcadores de plantilla")
            ' Formato de la empresa: celdas gris claro y encabezados gris oscuro de la plantilla.
            StringAssert.Contains(xml, "E5EAEE")
            StringAssert.Contains(xml, "Wingdings 2")   ' casillas ✓ de la plantilla
            Assert.IsFalse(texto.Contains("Ricardo León"), "el texto de ejemplo de la plantilla no debe aparecer")
            Assert.IsTrue(nImagenes >= 7, $"se esperaban al menos 7 figuras, hay {nImagenes}")
        Finally
            For Each m In agregados : p.Elementos.Muros.Lista_Muros.Remove(m) : Next
            p.Info.Area = areaPrev
            p.ResultadosGlobales.DerivasX.Clear() : p.ResultadosGlobales.DerivasY.Clear()
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub


    ' ── Densidad, área y plantilla (2026-12-03) ──────────────────────────────

    <TestMethod>
    Public Sub Densidad_UsaLaSeccionDeBaseYElAreaActual()
        Dim cm As New cMuros With {.Lista_Muros = New List(Of Muro) From {
            MuroDe("MX1", eDireccion.X, True, 0, 0, 0, 0.3F, 0.2F, 0.15F),
            MuroDe("MY1", eDireccion.Y, True, 0, 0, 0, 0.2F, 0.2F, 0.2F)}}
        ' La lista viene de arriba hacia abajo: la "última" sección ya no es la base.
        cm.Lista_Muros(0).Lista_Secciones.Reverse()
        MurosMacroService.ActualizarDensidades(cm, 0)
        Assert.AreEqual(0.0F, cm.Densidad_X, "sin área queda en 0")
        MurosMacroService.ActualizarDensidades(cm, 200)
        Assert.AreEqual(0.3 * 4 / 200, cm.Densidad_X, 0.000001)
        Assert.AreEqual(0.2 * 4 / 200, cm.Densidad_Y, 0.000001)
        Assert.AreEqual(cm.Densidad_X / 3, cm.IM_X, 0.000001)
    End Sub

    <TestMethod>
    Public Sub LeerNumero_AceptaPuntoOComa()
        Dim v As Double
        Assert.IsTrue(MurosMacroService.LeerNumero("350.5", v)) : Assert.AreEqual(350.5, v, 0.000001)
        Assert.IsTrue(MurosMacroService.LeerNumero("350,5", v)) : Assert.AreEqual(350.5, v, 0.000001)
        Assert.IsTrue(MurosMacroService.LeerNumero("1.250,75", v)) : Assert.AreEqual(1250.75, v, 0.000001)
        Assert.IsTrue(MurosMacroService.LeerNumero("1,250.75", v)) : Assert.AreEqual(1250.75, v, 0.000001)
        Assert.IsFalse(MurosMacroService.LeerNumero("", v))
        Assert.IsFalse(MurosMacroService.LeerNumero("abc", v))
    End Sub

    <TestMethod>
    Public Sub Plantilla_MarcadorPartidoEnCorridasConservaElFormatoVecino()
        Dim p As New DocumentFormat.OpenXml.Wordprocessing.Paragraph(
            New DocumentFormat.OpenXml.Wordprocessing.Run(New DocumentFormat.OpenXml.Wordprocessing.Text("Área: {")),
            New DocumentFormat.OpenXml.Wordprocessing.Run(New DocumentFormat.OpenXml.Wordprocessing.Text("Area_Planta")),
            New DocumentFormat.OpenXml.Wordprocessing.Run(New DocumentFormat.OpenXml.Wordprocessing.Text("} m")),
            New DocumentFormat.OpenXml.Wordprocessing.Run(New DocumentFormat.OpenXml.Wordprocessing.Text("2")))
        InformeEstadoMurosService.ReemplazarEnParrafo(p, New Dictionary(Of String, String) From {{"Area_Planta", "350"}, {"Otro", "x"}})
        Dim textos = p.Descendants(Of DocumentFormat.OpenXml.Wordprocessing.Text)().Select(Function(t) t.Text).ToList()
        Assert.AreEqual("Área: 350 m2", String.Concat(textos))
        Assert.AreEqual("2", textos.Last(), "la corrida del superíndice no se toca")
    End Sub

    <TestMethod>
    Public Sub Plantilla_TieneTodosLosMarcadoresQueLlenaArco()
        Dim xml As String
        Dim bytes = DirectCast(New Resources.ResourceManager("ARCO.Resources", GetType(Proyecto).Assembly).GetObject("PlantillaInformeEstadoMuros"), Byte())
        Using ms As New MemoryStream(bytes), z As New ZipArchive(ms)
            Using r As New StreamReader(z.GetEntry("word/document.xml").Open())
                xml = r.ReadToEnd()
            End Using
        End Using
        Dim texto = Regex.Replace(xml, "<[^>]+>", "")
        Dim claves = InformeEstadoMurosService.Textos(New OpcionesInformeEstadoMuros(), DatosBase()).Keys.ToList()
        claves.AddRange({"Grafico_Derivas", "Grafico_ALR_Muros", "Grafico_MurosProtagonicosPlanta", "Grafico_SeleccionMurosProtagonicos",
                         "Grafico_EspesorMurosPlanta", "Grafico_EspesorMurosAltura", "Grafico_PorcentajeMurosEspesor",
                         "Grafico_ALR_Grupos", "Grafico_FactorForma", "Grafico_ALR_Todos", "Figura_Proyecto", "Recomendaciones"})
        For Each c In claves
            StringAssert.Contains(texto, "{" & c & "}", c)
        Next
        For Each m As Match In Regex.Matches(texto, "\{([A-Za-z0-9_]+)\}")
            Assert.IsTrue(claves.Contains(m.Groups(1).Value), "marcador sin contenido: " & m.Value)
        Next
    End Sub

    <TestMethod>
    Public Sub PerfilDerivas_EditadoReemplazaLoDeEtabsYLoDice()
        Dim d = DatosBase()
        d.DerivasX.AddRange({Deriva("P1", 3, 0.002), Deriva("P2", 6, 0.004)})
        d.DerivasY.Add(Deriva("P2", 6, 0.005))
        d.FuenteDerivas = "desplazamientos de piso"
        Dim perfil = PerfilDerivasInforme.DesdeDatos(d)
        Assert.AreEqual(2, perfil.Filas.Count)
        Assert.IsTrue(Double.IsNaN(perfil.Filas(0).Y), "P1 sin deriva Y")

        perfil.Filas(1).Y = 0.012 : perfil.Editado = True
        Dim d2 = DatosBase()
        perfil.AplicarA(d2)
        Assert.AreEqual(2, d2.DerivasX.Count)
        Assert.AreEqual(0.012, d2.DerivasY.Single().Deriva, 0.0000001)
        StringAssert.Contains(d2.FuenteDerivas, "revisado por el ingeniero")
        Assert.AreEqual(VerificacionInforme.NoCumple, InformeEstadoMurosRedaccion.Derivas(d2).Verificacion)
    End Sub

    <TestMethod>
    Public Sub Checklists_SeGuardanEnElProyectoYSobrevivenAlSerializar()
        ' cMuros.ChecklistInfoRecibida/DetallesAvance persisten el estado que el ingeniero
        ' puso en el diálogo. Si no se serializan, al reabrir el proyecto se perdería todo.
        Dim p As New Proyecto()
        p.Elementos.Muros.ChecklistInfoRecibida = New List(Of ItemChecklistInforme) From {
            New ItemChecklistInforme("Planos Arquitectónicos", "Recibido") With {.Observaciones = "Rev. 03"},
            New ItemChecklistInforme("Estudio de suelos", "Parcial") With {.Observaciones = "Falta anexo B"}
        }
        p.Elementos.Muros.ChecklistDetallesAvance = New List(Of ItemChecklistInforme) From {
            New ItemChecklistInforme("Modelo estructural", "Completo")
        }

        Dim bf As New System.Runtime.Serialization.Formatters.Binary.BinaryFormatter()
        Dim buf As New MemoryStream()
#Disable Warning SYSLIB0011
        bf.Serialize(buf, p)
        buf.Position = 0
        Dim p2 = CType(bf.Deserialize(buf), Proyecto)
#Enable Warning SYSLIB0011

        Dim ir = p2.Elementos.Muros.ChecklistInfoRecibida
        Assert.AreEqual(2, ir.Count)
        Assert.AreEqual("Recibido", ir(0).Estado)
        Assert.AreEqual("Rev. 03", ir(0).Observaciones)
        Assert.AreEqual("Parcial", ir(1).Estado)
        Assert.AreEqual("Completo", p2.Elementos.Muros.ChecklistDetallesAvance.Single().Estado)
    End Sub

    <TestMethod>
    Public Sub NombreArchivoPorDefecto_IncluyeCodigoYNombre_YSaneaCaracteres()
        Dim f = New Date(2026, 12, 4)
        Assert.AreEqual("Reporte_Inicial_P-2026-038_La_Colina_20261204",
                        Form_InformeEstadoMuros.NombreArchivoPorDefecto("P-2026-038", "La Colina", f))
        Assert.AreEqual("Reporte_Inicial_La_Colina_20261204",
                        Form_InformeEstadoMuros.NombreArchivoPorDefecto("", "La Colina", f))
        Assert.AreEqual("Reporte_Inicial_20261204",
                        Form_InformeEstadoMuros.NombreArchivoPorDefecto(Nothing, Nothing, f))
        ' Caracteres inválidos del sistema de archivos se vuelven "_"
        Assert.AreEqual("Reporte_Inicial_PRJ_42_Proyecto_Edificio_20261204",
                        Form_InformeEstadoMuros.NombreArchivoPorDefecto("PRJ/42", "Proyecto:Edificio", f))
    End Sub

    <TestMethod>
    Public Sub TituloDocx_ReemplazadoPorReporteInicialDeMuros()
        ' El cuerpo del .docx no debe decir "Informe de estado del proyecto" (la plantilla lo trae
        ' pero el servicio lo reemplaza al vuelo por "Reporte Inicial de Muros"). El estilo de la
        ' plantilla sigue imprimiéndolo en mayúsculas (text-transform), así que al ingeniero le
        ' llega "REPORTE INICIAL DE MUROS" como header.
        Dim p As New Proyecto()
        p.Info.Nombre = "Proy"
        p.Info.Area = 400
        p.Elementos.Muros.Lista_Muros.Add(MuroDe("MX1", eDireccion.X, True, 0.1F, 0.2F, 0.6F, 0.2F, 0.2F, 0.2F, 0.2F))
        p.Elementos.Muros.Lista_Muros.Add(MuroDe("MY1", eDireccion.Y, True, 0.1F, 0.15F, 0.6F, 0.2F, 0.2F, 0.2F, 0.2F))

        Dim ruta = Path.Combine(Path.GetTempPath(), "arco_reporte_test_" & Guid.NewGuid().ToString("N") & ".docx")
        Try
            InformeEstadoMurosService.GenerarInforme(p, New OpcionesInformeEstadoMuros With {.NombreProyecto = "Proy"}, ruta)
            Dim body = TextoDe(ruta, "word/document.xml")
            StringAssert.Contains(body, "Reporte Inicial de Muros", "El cuerpo del .docx debe traer el nuevo título.")
            Assert.IsFalse(body.Contains("Informe de estado del proyecto"),
                           "El título viejo quedó sin reemplazar en el cuerpo del .docx.")
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

    Private Shared Function TextoDe(ruta As String, entrada As String) As String
        Using zip = ZipFile.OpenRead(ruta)
            Dim e = zip.GetEntry(entrada)
            If e Is Nothing Then Return ""
            Using r As New StreamReader(e.Open())
                Return r.ReadToEnd()
            End Using
        End Using
    End Function

    <TestMethod>
    Public Sub Checklists_ProyectoViejoSinLista_QuedaEnNothing()
        ' .esm guardados antes de 2026-12-04 no tienen el campo; OnDeserialized debe dejarlo
        ' en Nothing (no inventar defaults) y el diálogo debe tratarlo como "usar Pendiente".
        Dim p As New Proyecto()
        ' No asignamos las listas: simulan proyecto viejo recién deserializado.
        Assert.IsNull(p.Elementos.Muros.ChecklistInfoRecibida)
        Assert.IsNull(p.Elementos.Muros.ChecklistDetallesAvance)
    End Sub

    <TestMethod>
    Public Sub Huella_FactorDeFormaNoIncluyeElOrigen()
        Dim p As New Proyecto()
        Dim mx = MuroDe("MX1", eDireccion.X, True, 0, 0, 0, 0.2F) : mx.Coor_X = 100 : mx.Coor_Y = 50   ' Lw 4 en X
        Dim my = MuroDe("MY1", eDireccion.Y, True, 0, 0, 0, 0.2F) : my.Coor_X = 120 : my.Coor_Y = 50   ' Lw 4 en Y
        p.Elementos.Muros.Lista_Muros.AddRange({mx, my})
        Dim d = InformeEstadoMurosDatos.Recopilar(p)
        Assert.AreEqual(22.1, d.LargoX, 0.001)    ' de 98 a 120.1
        Assert.AreEqual(4.0, d.LargoY, 0.001)     ' de 48 a 52
        Assert.AreEqual(22.1 / 4.0, d.FactorForma, 0.001)
        Dim png = InformeEstadoMurosGraficos.FactorForma(d)
        Assert.IsNotNull(png)
    End Sub

    ' ── Límite de deriva del proyecto (2026-12-10) ───────────────────────────

    <TestMethod>
    Public Sub LimiteDeriva_AjustadoDecideYSeDiceEnElTexto()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P4", 12, 0.0115)) : d.DerivasY.Add(Deriva("P4", 12, 0.009))
        Assert.AreEqual(VerificacionInforme.NoCumple, InformeEstadoMurosRedaccion.Derivas(d).Verificacion)
        d.LimDeriva.Elastico = 0.0125
        d.LimDeriva.Sustento = "análisis no lineal."
        Dim s = InformeEstadoMurosRedaccion.Derivas(d)
        Assert.AreEqual(VerificacionInforme.Cumple, s.Verificacion)
        StringAssert.Contains(s.Texto, "inferior al límite de 1,25 % adoptado para el proyecto (el numeral A.6.4.1 de la NSR-10 fija 1,0 %)")
        StringAssert.Contains(s.Texto, "Sustento del límite adoptado: análisis no lineal.")
        Dim rec = String.Join("|", InformeEstadoMurosRedaccion.Recomendaciones(d))
        StringAssert.Contains(rec, "cumplen el límite adoptado para el proyecto")
    End Sub

    <TestMethod>
    Public Sub LimiteDeriva_FisuradoSigueAlElasticoSalvoQueSeFije()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P4", 12, 0.008)) : d.DerivasY.Add(Deriva("P4", 12, 0.008))
        d.DerivasCrX.Add(Deriva("P4", 12, 0.016)) : d.DerivasCrY.Add(Deriva("P4", 12, 0.012))
        Assert.AreEqual(0.01 / 0.7, d.LimDeriva.Fisurado, 0.0000001)
        Assert.AreEqual(VerificacionInforme.NoCumple, InformeEstadoMurosRedaccion.Derivas(d).Verificacion)
        d.LimDeriva.Elastico = 0.012     ' 1.2 / 0.7 = 1.71 % > 1.6 %
        Assert.AreEqual(VerificacionInforme.Cumple, InformeEstadoMurosRedaccion.Derivas(d).Verificacion)
        d.LimDeriva.FisuradoPropio = 0.015
        Dim s = InformeEstadoMurosRedaccion.Derivas(d)
        Assert.AreEqual(VerificacionInforme.NoCumple, s.Verificacion)
        StringAssert.Contains(s.Texto, "1,60 % en X y 1,20 % en Y, por encima del límite de 1,5 % adoptado")
    End Sub

    <TestMethod>
    Public Sub LimiteDeriva_SeGuardaEnElProyecto_YEsmViejoTomaLaNorma()
        Dim cm As New cMuros With {.Opt_Deriva_Limite = 0, .Opt_Deriva_Sustento = Nothing}
        Dim lim = MurosAlturaService.LimitesDeriva.De(cm)
        Assert.AreEqual(0.01, lim.Elastico)
        Assert.IsFalse(lim.ElasticoAjustado)
        lim.Elastico = 0.012 : lim.FisuradoPropio = 0.0171      ' 1.71 % es 1.2/0.7 redondeado: sigue automático
        lim.Guardar(cm)
        Assert.AreEqual(0.0F, cm.Opt_Deriva_Limite_Fis)
        lim.FisuradoPropio = 0.02 : lim.Guardar(cm)
        Dim bf As New System.Runtime.Serialization.Formatters.Binary.BinaryFormatter()
        Using ms As New System.IO.MemoryStream()
            bf.Serialize(ms, cm) : ms.Position = 0
            Dim copia = MurosAlturaService.LimitesDeriva.De(DirectCast(bf.Deserialize(ms), cMuros))
            Assert.AreEqual(0.012, copia.Elastico) : Assert.AreEqual(0.02, copia.Fisurado)
        End Using
    End Sub


    ' ── Perfiles de deriva del plugin y redacción (2026-12-10) ───────────────

    <TestMethod>
    Public Sub Espesores_MuroDelgadoDesdeLaBase_NoEsReduccion()
        Dim g = New List(Of Muro) From {
            MuroDe("M1", eDireccion.X, True, 0.1F, 0.2F, 0.5F, 0.25F, 0.25F, 0.25F, 0.25F),
            MuroDe("M2", eDireccion.X, True, 0.1F, 0.2F, 0.4F, 0.25F, 0.25F, 0.25F, 0.25F),
            MuroDe("M3", eDireccion.X, True, 0.1F, 0.2F, 0.3F, 0.2F, 0.2F, 0.2F, 0.2F)}
        Dim e = InformeEstadoMurosDatos.EspesoresDe(g, eDireccion.X, True, MurosAlturaService.Pisos(g))
        Assert.AreEqual("de los 3 muros protagónicos en X, 2 tienen 0,25 m en toda la altura; 1 tiene 0,20 m en toda la altura",
                        InformeEstadoMurosRedaccion.DescribirGrupo(e))
    End Sub

    Private Shared Function Punto(piso As String, z As Double, razon As Double) As cPuntoDeriva
        Return New cPuntoDeriva With {.Piso = piso, .Elevacion = z, .Razon = razon}
    End Function

    Private Shared Function ProyectoConPerfiles() As Proyecto
        Dim p As New Proyecto()
        p.Elementos.Muros = New cMuros With {.Lista_Muros = New List(Of Muro) From {
            MuroDe("MX1", eDireccion.X, True, 0.1F, 0.2F, 0.5F, 0.2F, 0.2F, 0.2F, 0.2F)}}
        Dim snap = Function(f As Double) New cPerfilDerivaSnapshot With {.Perfiles = New Dictionary(Of String, cPerfilDirXY) From {
            {"Entrepiso", New cPerfilDirXY With {
                .X = New List(Of cPuntoDeriva) From {Punto("P2", 6, 0.009 * f), Punto("P1", 3, 0.004 * f), Punto("P1", 3, 0.005 * f), Punto("P2", 6, 0.009 * f)},
                .Y = New List(Of cPuntoDeriva) From {Punto("P1", 3, 0.003 * f)}}},
            {"Tangente", New cPerfilDirXY With {
                .X = New List(Of cPuntoDeriva) From {Punto("P1", 3, 0.002 * f)},
                .Y = New List(Of cPuntoDeriva) From {Punto("P1", 3, 0.0025 * f)}}},
            {"CentroMasa", New cPerfilDirXY With {.X = New List(Of cPuntoDeriva), .Y = New List(Of cPuntoDeriva)}}}}
        p.ParametrosSismicos.PerfilDeriva_Elastico = snap(1)
        p.ParametrosSismicos.PerfilDeriva_Fisurado = snap(1.5)
        p.ParametrosSismicos.ModoDerivaPreferido = "Tangente"
        Return p
    End Function

    <TestMethod>
    Public Sub PerfilesDeriva_PorDefectoElPreferidoDelPlugin_YElElegidoManda()
        Dim p = ProyectoConPerfiles()
        CollectionAssert.AreEqual(New String() {"Tangente", "Entrepiso"}, PerfilesDeriva.Disponibles(p.ParametrosSismicos), "el modo sin datos no se ofrece")
        Dim d = InformeEstadoMurosDatos.Recopilar(p)
        Assert.AreEqual(0.002, d.DerivasX.Single().Deriva, 0.0000001)
        Assert.AreEqual(0.003, d.DerivasCrX.Single().Deriva, 0.0000001, "también el fisurado")
        StringAssert.Contains(InformeEstadoMurosRedaccion.Derivas(d).Texto, "deriva tangente")

        p.Elementos.Muros.Opt_Deriva_Perfil = "Entrepiso"
        d = InformeEstadoMurosDatos.Recopilar(p)
        Assert.AreEqual(2, d.DerivasX.Count, "una por piso aunque el plugin repita filas")
        Assert.AreEqual("P1", d.DerivasX(0).Piso)
        Assert.AreEqual(0.005, d.DerivasX(0).Deriva, 0.0000001, "la mayor del piso")

        p.Elementos.Muros.Opt_Deriva_Perfil = PerfilesDeriva.ETABS
        Assert.AreEqual(0, InformeEstadoMurosDatos.Recopilar(p).DerivasX.Count, "sin tabla de ETABS no se mezclan los del plugin")
        p.Elementos.Muros.Opt_Deriva_Perfil = "CentroMasa"
        Assert.AreEqual("Tangente", PerfilesDeriva.Elegido(p.Elementos.Muros, p.ParametrosSismicos), "un modo sin datos no se usa")
        Assert.AreEqual(PerfilesDeriva.ETABS, PerfilesDeriva.Elegido(New cMuros(), New cParametrosSismicos()), "proyecto sin JSON: como antes")
    End Sub

    <TestMethod>
    Public Sub Derivas_ModeloNoIncluido_NoDecideNiSeRedacta()
        Dim d = DatosBase()
        d.DerivasX.Add(Deriva("P4", 12, 0.008)) : d.DerivasY.Add(Deriva("P4", 12, 0.006))
        d.DerivasCrX.Add(Deriva("P4", 12, 0.02)) : d.DerivasCrY.Add(Deriva("P4", 12, 0.01))
        d.IncluirAgrietada = False
        Dim s = InformeEstadoMurosRedaccion.Derivas(d)
        Assert.AreEqual(VerificacionInforme.Cumple, s.Verificacion)
        Assert.IsFalse(s.Texto.Contains("E·Icr"))
        d.IncluirAgrietada = True : d.IncluirElastica = False
        s = InformeEstadoMurosRedaccion.Derivas(d)
        Assert.AreEqual(VerificacionInforme.NoCumple, s.Verificacion)
        StringAssert.Contains(s.Texto, "1,40 % en X y 0,70 % en Y, por encima del límite de 1,0 %")
        Assert.IsFalse(s.Texto.Contains("E·Ig)"))
    End Sub

    <TestMethod>
    Public Sub Recomendaciones_DicenDireccionPisosYMuros_YLaRigidez()
        Dim d = DatosBase()
        d.DerivasX.AddRange({Deriva("P1", 3, 0.005), Deriva("P2", 6, 0.012), Deriva("P3", 9, 0.013)})
        d.DerivasY.AddRange({Deriva("P1", 3, 0.005), Deriva("P2", 6, 0.011), Deriva("P3", 9, 0.009)})
        d.RigidezX = 20.8 : d.RigidezY = 22.8
        Dim l = InformeEstadoMurosRedaccion.Recomendaciones(d)
        StringAssert.Contains(l(0), "Rigidizar la estructura en X")
        StringAssert.Contains(l(0), "desde el piso P2 hacia arriba")
        StringAssert.Contains(l(0), "En Y también se supera, en el piso P2")
        Assert.IsTrue(l.Exists(Function(x) x.Contains("H/Tcr (20,8) está cerca de la zona flexible")))
        Assert.IsTrue(l.Exists(Function(x) x.Contains("no protagónicos") AndAlso x.Contains("MX2 (40,0 %)")))
        StringAssert.Contains(InformeEstadoMurosRedaccion.Derivas(d).Texto, "20,8 en X y 22,8 en Y: zona de transición, cerca del límite flexible")
        Assert.AreEqual("", InformeEstadoMurosRedaccion.Rigidez(DatosBase()), "sin periodos no se comenta")
    End Sub

    <TestMethod>
    Public Sub ALR_NombraLosNoProtagonicosMasCargados()
        Dim d = DatosBase()
        d.ALR(1).ALR_D = 0.296
        StringAssert.Contains(InformeEstadoMurosRedaccion.ALR(d).Texto, "1 pasa del nivel moderado (20 %); los más cargados: MX2 (29,6 %)")
    End Sub

    <TestMethod>
    Public Sub UnidadJunta_NoSeparaElPorcentaje()
        Assert.AreEqual("1,32" & ChrW(160) & "% en X y 0,20" & ChrW(160) & "m, 5 muros", InformeEstadoMurosService.UnidadJunta("1,32 % en X y 0,20 m, 5 muros"))
    End Sub
End Class
