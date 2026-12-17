Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.IO
Imports ClosedXML.Excel
Imports ARCO

''' <summary>
''' Pruebas del PiloteReporteExcelService. Verifican que el archivo se genere,
''' tenga las 7 hojas esperadas, los encabezados correctos, y que no aborte
''' con un modelo vacío (caso sin apoyos).
''' </summary>
<TestClass>
Public Class PiloteReporteExcelTests

    Private _tempFile As String

    <TestInitialize>
    Public Sub Setup()
        _tempFile = Path.Combine(Path.GetTempPath(),
                                 "arco_test_pilotes_" & Guid.NewGuid().ToString("N") & ".xlsx")
    End Sub

    <TestCleanup>
    Public Sub Teardown()
        Try
            If File.Exists(_tempFile) Then File.Delete(_tempFile)
        Catch
            ' Best-effort; no bloquea la prueba si Windows aún tiene el archivo.
        End Try
    End Sub

    Private Function ContenedorConDatos() As cPilotes
        Dim c As New cPilotes()
        c.TiposPilote.Add(New TipoPilote With {
            .Nombre = "PP60", .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6, .Longitud = 15,
            .Qc_Admisible = 2000, .Qt_Admisible = 0,
            .Fc = 21, .Fy = 420, .NumBarras_Long = 6, .Diametro_Barra_Long = "#5"
        })
        Dim td As New TipoDado With {.Nombre = "D1", .Descripcion = "Dado 2x2 PP60"}
        td.Pilotes.Add(New PilotePosicion(-0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-0.9, 0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, 0.9, "PP60"))
        td.Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6)
        c.TiposDado.Add(td)

        Dim d As New Dado With {
            .JointLabel = "J1", .NombreTipoDado = "D1",
            .SourceType = "Frame", .X_Global = 0, .Y_Global = 0
        }
        d.Combinaciones.Add(New CombinacionDado With {
            .LoadCase = "Du1", .FZ = 4000, .MX = 0, .MY = 0
        })
        c.Dados.Add(d)
        c.Lista_Combinaciones.Add("Du1")
        c.ListA_Combinaciones_Design.Add("Du1")
        td.NumBarras_Inf_X = 15 : td.Diametro_Barras_Inf_X = "#6"
        td.NumBarras_Inf_Y = 15 : td.Diametro_Barras_Inf_Y = "#6"
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)
        Return c
    End Function

    <TestMethod>
    Public Sub Exportar_GeneraArchivoCon8Hojas()
        Dim c = ContenedorConDatos()
        Dim r = PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)

        Assert.IsTrue(r.Exito, "La exportación debe tener éxito: " & r.Mensaje)
        Assert.IsTrue(File.Exists(_tempFile), "El archivo debe existir en disco.")
        Assert.AreEqual(8, r.NumHojas)
    End Sub

    <TestMethod>
    Public Sub Exportar_IncluyeHojasEsperadas()
        Dim c = ContenedorConDatos()
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)

        Using wb As New XLWorkbook(_tempFile)
            Dim nombres = wb.Worksheets.Select(Function(w) w.Name).ToList()
            CollectionAssert.Contains(nombres, "Resumen")
            CollectionAssert.Contains(nombres, "Apoyos")
            CollectionAssert.Contains(nombres, "STM")
            CollectionAssert.Contains(nombres, "Punz. por pilote")
            CollectionAssert.Contains(nombres, "Catálogo Pilotes")
            CollectionAssert.Contains(nombres, "Catálogo Dados")
            CollectionAssert.Contains(nombres, "Combinaciones")
        End Using
    End Sub

    <TestMethod>
    Public Sub Exportar_HojaPunzPilote_UnaFilaPorPilote()
        ' Dado base 4 pilotes → la hoja debe tener 4 filas de datos (encabezado + 4).
        Dim c = ContenedorConDatos()
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)
        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("Punz. por pilote")
            Assert.AreEqual("Joint/Pier", ws.Cell(1, 1).GetString())
            Assert.AreEqual("C/D", ws.Cell(1, 12).GetString())
            ' Fila 2..5 deben estar pobladas (P1..P4).
            Assert.AreEqual("P1", ws.Cell(2, 3).GetString())
            Assert.AreEqual("P4", ws.Cell(5, 3).GetString())
        End Using
    End Sub

    <TestMethod>
    Public Sub Exportar_HojaApoyos_TieneColumnasDeFlexionCortantePunz()
        Dim c = ContenedorConDatos()
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)
        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("Apoyos")
            ' Según el orden de ExportarApoyos: col 24=Flex X, 25=Flex Y, 26=Cort X,
            ' 27=Cort Y, 28=Punz pil, 29=Pilote crít, 30=C/D mín, 31=No cumplen.
            Assert.AreEqual("C/D flexión X", ws.Cell(1, 24).GetString())
            Assert.AreEqual("C/D flexión Y", ws.Cell(1, 25).GetString())
            Assert.AreEqual("C/D cortante X", ws.Cell(1, 26).GetString())
            Assert.AreEqual("C/D cortante Y", ws.Cell(1, 27).GetString())
            Assert.AreEqual("C/D punz. pilote", ws.Cell(1, 28).GetString())
            Assert.AreEqual("Pilote crítico punz.", ws.Cell(1, 29).GetString())
        End Using
    End Sub

    <TestMethod>
    Public Sub Exportar_HojaSTM_LlenaChequeosDelDado()
        Dim c = ContenedorConDatos()
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)

        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("STM")
            Assert.AreEqual("J1", ws.Cell(2, 1).GetString())
            Assert.AreEqual("D1", ws.Cell(2, 2).GetString())
            ' Col 9 = Refuerzo X ("15 × #6") y col 10 = C/D tensor X.
            Assert.IsTrue(ws.Cell(2, 9).GetString().Contains("#6"),
                $"Refuerzo X debe mostrarse, obtuvo '{ws.Cell(2, 9).GetString()}'.")
            Dim cdX = ws.Cell(2, 10).GetDouble()
            Assert.IsTrue(cdX > 1.0, $"C/D tensor X con 15#6 debe cumplir, obtuvo {cdX:0.00}.")
        End Using
    End Sub

    ''' <summary>As req / prov / C-D del tensor deben ser coherentes cuando X ≠ Y (salían cruzados).</summary>
    <TestMethod>
    Public Sub Exportar_HojaSTM_ProvistoCoherenteConElCD_ConAdicional()
        Dim c = ContenedorConDatos()
        c.TiposDado(0).NumBarrasAd_Inf_Y = 10 : c.TiposDado(0).Diametro_BarrasAd_Inf_Y = "#5"
        PiloteService.EvaluarTodos(c) : STMService.EvaluarTodos(c) : DadoChequeosService.EvaluarTodos(c)
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)
        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("STM")
            Assert.AreEqual("15 × #6 + 10 × #5", ws.Cell(2, 9).GetString())
            Assert.AreEqual("15 × #6", ws.Cell(2, 13).GetString())
            For Each k In {7, 11}
                Assert.AreEqual(ws.Cell(2, k + 1).GetDouble() / ws.Cell(2, k).GetDouble(), ws.Cell(2, k + 3).GetDouble(), 0.01)
            Next
            Dim cat = wb.Worksheet("Catálogo Dados")
            Assert.AreEqual("15 × #6 + 10 × #5", cat.Cell(2, 16).GetString())
            Assert.AreEqual("—", cat.Cell(2, 21).GetString())
        End Using
    End Sub

    <TestMethod>
    Public Sub Exportar_HojaApoyos_UsaDatosDelDado()
        Dim c = ContenedorConDatos()
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)

        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("Apoyos")
            Assert.AreEqual("J1", ws.Cell(2, 1).GetString(),
                "Primera fila de datos debe ser el apoyo J1.")
            Assert.AreEqual("Frame", ws.Cell(2, 2).GetString())
            Assert.AreEqual("D1", ws.Cell(2, 7).GetString())
        End Using
    End Sub

    <TestMethod>
    Public Sub Exportar_HojaCatalogoPilotes_CalculaChequeoEstructural()
        Dim c = ContenedorConDatos()
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)

        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("Catálogo Pilotes")
            Assert.AreEqual("PP60", ws.Cell(2, 1).GetString())
            ' φPn columna 15 debe ser > 0 (el chequeo estructural se corre vivo)
            Dim phiPn = ws.Cell(2, 15).GetDouble()
            Assert.IsTrue(phiPn > 0, "φPn debe calcularse en la hoja del catálogo. Obtenido: " & phiPn)
        End Using
    End Sub

    <TestMethod>
    Public Sub Exportar_ContenedorVacio_GeneraArchivoConMensaje()
        ' Caso borde: contenedor sin apoyos/tipos. No debe fallar — genera el
        ' archivo con mensajes "sin datos" en cada hoja, para que el usuario
        ' igual tenga el reporte "vacío" como placeholder.
        Dim c As New cPilotes()
        Dim r = PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)
        Assert.IsTrue(r.Exito, "Un modelo vacío igual debe generar un archivo válido.")
        Assert.AreEqual(8, r.NumHojas)
    End Sub

    <TestMethod>
    Public Sub Exportar_HojaCombinaciones_DistingueCombosEnDiseno()
        Dim c = ContenedorConDatos()
        c.Lista_Combinaciones.Add("Du2")   ' no seleccionada para diseño
        PiloteReporteExcelService.Exportar(c, Nothing, _tempFile)

        Using wb As New XLWorkbook(_tempFile)
            Dim ws = wb.Worksheet("Combinaciones")
            ' Du1 está en diseño ("Sí"); Du2 no ("No").
            Dim filaDu1 = -1, filaDu2 = -1
            For fila = 2 To 10
                Dim nombre = ws.Cell(fila, 1).GetString()
                If nombre = "Du1" Then filaDu1 = fila
                If nombre = "Du2" Then filaDu2 = fila
            Next
            Assert.IsTrue(filaDu1 > 0 AndAlso filaDu2 > 0, "Deben aparecer Du1 y Du2.")
            Assert.AreEqual("Sí", ws.Cell(filaDu1, 2).GetString())
            Assert.AreEqual("No", ws.Cell(filaDu2, 2).GetString())
        End Using
    End Sub

End Class
