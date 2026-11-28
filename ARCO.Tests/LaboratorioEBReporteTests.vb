Imports System.Drawing
Imports System.Linq
Imports ClosedXML.Excel
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.LaboratorioEB

''' <summary>Reporte Excel del laboratorio de EB: hojas, leyenda experimental y valores del muro de referencia.</summary>
<TestClass>
Public Class LaboratorioEBReporteTests

    Private Shared Function Datos(Optional conImagen As Boolean = False) As DatosReporteLabEB
        Dim ev As New EvaluadorLabEB(ReferenciaLabEB.Muro(), ReferenciaLabEB.Seccion())
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = 0.285, .FactorLpLw = 0.5, .FraccionPlastica = 0.65}
        Dim todos = ev.EvaluarTodos(p)
        Return New DatosReporteLabEB With {.Muro = "Muro de referencia", .Parametros = p, .Todos = todos,
                                           .Lectura = LecturaLabEB.Generar(todos, p),
                                           .Imagen = If(conImagen, New Bitmap(120, 80), Nothing)}
    End Function

    <TestMethod>
    Public Sub TieneLasHojasYLaLeyendaExperimental()
        Using wb = ReporteLabEB.Generar(Datos(conImagen:=True))
            CollectionAssert.AreEqual({"Resumen", "Por nivel", "Perfil", "Gráficas"}, wb.Worksheets.Select(Function(w) w.Name).ToArray())
            For Each ws In wb.Worksheets
                Assert.AreEqual(ReporteLabEB.LEYENDA, ws.Cell(2, 1).GetString(), $"leyenda en {ws.Name}")
            Next
            Assert.AreEqual(1, wb.Worksheet("Gráficas").Pictures.Count)
        End Using
    End Sub

    <TestMethod>
    Public Sub ResumenTraeElMetodoANormativoConSuIndice()
        Using wb = ReporteLabEB.Generar(Datos())
            Dim ws = wb.Worksheet("Resumen")
            Dim filaA = ws.RowsUsed().First(Function(r) r.Cell(1).GetString() = "A" AndAlso r.Cell(3).GetString() = "Normativo")
            Assert.AreEqual(1.1505, Double.Parse(filaA.Cell(4).GetString(), Globalization.CultureInfo.InvariantCulture), 0.001, "C/Clim de la base del caso de referencia")
            Assert.AreEqual("Excede", filaA.Cell(5).GetString())
            Assert.IsFalse(wb.Worksheets.Contains("Gráficas"), "sin imagen no hay hoja de gráficas")
        End Using
    End Sub

    <TestMethod>
    Public Sub PorNivelUnaFilaPorMetodoYNivelYPerfilConLEBh()
        Dim d = Datos()
        Using wb = ReporteLabEB.Generar(d)
            Dim esperadas = d.Todos.Values.Sum(Function(e) e.Metodo.Niveles.Count)
            Assert.AreEqual(esperadas, wb.Worksheet("Por nivel").RowsUsed().Count() - 3, "título + leyenda + encabezado")
            Dim perfil = wb.Worksheet("Perfil")
            Assert.AreEqual(0.4074, perfil.Cell(5, 8).GetDouble(), 0.001, "LEB,h de la base (método A)")
        End Using
    End Sub

    <TestMethod>
    Public Sub SeGuardaEnDiscoYSeVuelveAAbrir()
        Dim ruta = IO.Path.Combine(IO.Path.GetTempPath(), $"LabEB_{Guid.NewGuid():N}.xlsx")
        Try
            Using wb = ReporteLabEB.Generar(Datos(conImagen:=True))
                wb.SaveAs(ruta)
            End Using
            Using wb2 As New XLWorkbook(ruta)
                Assert.AreEqual(4, wb2.Worksheets.Count)
                Assert.AreEqual(1, wb2.Worksheet("Gráficas").Pictures.Count)
            End Using
        Finally
            If IO.File.Exists(ruta) Then IO.File.Delete(ruta)
        End Try
    End Sub

    <TestMethod>
    Public Sub TextosDeIndice()
        Assert.AreEqual("∞ (aplast.)", ReporteLabEB.TextoIndice(Double.PositiveInfinity))
        Assert.AreEqual("—", ReporteLabEB.TextoIndice(Double.NaN))
        Assert.AreEqual("0.500", ReporteLabEB.TextoIndice(0.5))
    End Sub

    <TestMethod, ExpectedException(GetType(ArgumentException))>
    Public Sub SinResultadosNoGeneraUnLibroVacio()
        ReporteLabEB.Generar(New DatosReporteLabEB())
    End Sub

End Class
