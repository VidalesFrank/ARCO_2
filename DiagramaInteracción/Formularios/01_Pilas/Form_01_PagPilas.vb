Imports System.Data.OleDb
Imports System.IO
Imports System.Linq
Imports System.Windows.Forms.DataVisualization.Charting
Imports ARCO.Funciones_00_Varias
Imports ARCO.PilaService
Imports Excel = Microsoft.Office.Interop.Excel
Public Class Form_01_PagPilas
    Public Shared Proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto
    Public pictureBox4 As New PictureBox()

    '-------------------------------- INICIAR ANÁLISIS --------------------------------
    Public Sub Button1_Click(sender As Object, e As EventArgs) Handles Button1.Click

        Dim Lista_Elementos As New List(Of String)

        Lista_Elementos = Proyecto.Elementos.Pilas.Reactions.Select(Function(r) r.JointLabel) _
                                                        .Where(Function(x) Not String.IsNullOrWhiteSpace(x)) _
                                                        .Distinct() _
                                                        .OrderBy(Function(x) x) _
                                                        .ToList()

        Form_01_00_PagInfoPilas.Tabla_Elementos.Rows.Clear()

        ComboElementos.Items.Clear()

        Panel2.Controls.Add(pictureBox4)
        Me.Cursor = Cursors.WaitCursor
        ResumenDI.Rows.Clear()
        ResumenDI.Rows.Add()
        ResumenDI.Rows.Add()
        TablaRevi.Rows.Clear()
        Tabla_ResumenVisual.Rows.Clear()

        ResumenDI.Visible = True

        Try
        Proyecto.Elementos.Pilas.Esf_Adm_Est = If(String.IsNullOrWhiteSpace(EadmEst.Text), 0.0F, CSng(EadmEst.Text))
        Proyecto.Elementos.Pilas.Esf_Adm_Din = If(String.IsNullOrWhiteSpace(EadmDin.Text), 0.0F, CSng(EadmDin.Text))
        Proyecto.Elementos.Pilas.Esf_Frccion = If(String.IsNullOrWhiteSpace(Esf_Friccion.Text), 0.0F, CSng(Esf_Friccion.Text))

        Proyecto.Elementos.Pilas.Def_Uni_ConcAs = Convert.ToSingle(PagMateriales.ecu.Text)
        Proyecto.Elementos.Pilas.Fy = Convert.ToSingle(PagMateriales.Fy.Text)
        Proyecto.Elementos.Pilas.ModuloE_Acero = Convert.ToSingle(PagMateriales.Es.Text)

        ' Parámetros de sección leídos del UI — se propagan a cada Elemento_Pila vía PilaService.
        Dim params As New ParametrosSeccionPila With {
            .Df              = Convert.ToDouble(Diametro.Text),
            .Dc              = Convert.ToSingle(Dc.Text),
            .L_Pila          = Convert.ToSingle(Long_Pila.Text),
            .Fc              = Convert.ToSingle(T_fc.Text),
            .EsHueca         = Op_Seccion.Text = "Hueca",
            .EspAnillo       = If(Op_Seccion.Text = "Hueca", Convert.ToSingle(T_Espesor.Text), 0),
            .NBarraLong      = RefuerzoLong.Text,
            .CantBarrasLong  = Convert.ToInt32(NumRLong.Text),
            .NBarraTrans     = RefuerzoTransv.Text,
            .SeparacionTrans = Convert.ToSingle(Separacion.Text)
        }
        PilaService.CrearSeccionesDesdeParametros(Proyecto.Elementos.Pilas, params, Lista_Elementos)

        ' Poblar el DataGridView y agregar filas de revisión desde el modelo.
        For Each seccion As Elemento_Pila In Proyecto.Elementos.Pilas.ListaElementos
            Form_01_00_PagInfoPilas.Tabla_Elementos.Rows.Add()
            Dim te As DataGridViewRow = Form_01_00_PagInfoPilas.Tabla_Elementos.Rows(Form_01_00_PagInfoPilas.Tabla_Elementos.Rows.Count - 1)
            te.Cells(0).Value  = seccion.Name_Label
            te.Cells(1).Value  = seccion.Name_Elemento
            te.Cells(2).Value  = seccion.Df
            te.Cells(3).Value  = seccion.Dc
            te.Cells(4).Value  = seccion.L_Pila
            te.Cells(5).Value  = seccion.Opcion_Hueca
            te.Cells(6).Value  = seccion.Esp_Anillo
            te.Cells(7).Value  = seccion.N_Barra_Long
            te.Cells(8).Value  = seccion.Acero_Long
            te.Cells(9).Value  = seccion.Cant_Barras_Long
            te.Cells(10).Value = seccion.fc

            TablaRevi.Rows.Add()
        Next

        If OpcionPila.Checked = True Then
            TablaRevi.Columns(1).HeaderText = "Ps Estática [kN]"
            TablaRevi.Columns(2).HeaderText = "Ps Dinámica [kN]"
            TablaRevi.Columns(3).HeaderText = "Pu Estática [kN]"
            TablaRevi.Columns(4).HeaderText = "Pu Dinámica [kN]"
            TablaRevi.Columns(5).HeaderText = "Pu Tracción [kN] (− = tracción)"
            TablaRevi.Columns(6).HeaderText = "Chequeo 1 (Ps E)"
            TablaRevi.Columns(7).HeaderText = "Chequeo 2 (Ps D)"
            TablaRevi.Columns(8).HeaderText = "Chequeo 3 (Pu E)"
            TablaRevi.Columns(9).HeaderText = "Chequeo 4 (Pu D)"
            TablaRevi.Columns(10).HeaderText = "Chequeo 5 (Pu T)"
            TablaRevi.Columns(11).HeaderText = "σ Transmitido Estático [kN/m2]"
            TablaRevi.Columns(12).HeaderText = "σ Transmitido Dinámico [kN/m2]"
            TablaRevi.Columns(13).HeaderText = "Q Total / Ps Est. (C/D)"
            TablaRevi.Columns(14).HeaderText = "Q Total / Ps Din. (C/D)"
            TablaRevi.Columns(15).HeaderText = "φVn [kN]"
            TablaRevi.Columns(16).HeaderText = "Vu [kN]"
            TablaRevi.Columns(17).HeaderText = "φVn/Vu"
            TablaRevi.Columns(18).HeaderText = "Cortante (resultante)"
            TablaRevi.Columns(19).Visible = False   ' un solo veredicto: la resultante de V2 y V3
            TablaRevi.Columns(20).HeaderText = "ρ Col [%]"
            TablaRevi.Columns(21).HeaderText = "Capacidad/Demanda (Cortes)"
            TablaRevi.Columns(22).HeaderText = "Capacidad/Demanda (Recta)"
        End If

        ComboElementos.Visible = True
        Form_01_00_PagInfoPilas.Show()
        Catch ex As FormatException
            Logger.Warning("Form_01_PagPilas.Button1_Click", "Dato de entrada inválido: " & ex.Message)
            MessageBox.Show("Verifique que todos los campos numéricos tengan valores válidos.", "Dato inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Catch ex As Exception
            Logger.Error(ex, "Form_01_PagPilas.Button1_Click", "Error durante el cálculo de pilas")
            MessageBox.Show("Error durante el cálculo. Revise el log para más detalles.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
        Me.Cursor = Cursors.Arrow
        End Try


    End Sub
    Public Sub PictureBox4_Paint(ByVal sender As Object, ByVal e As PaintEventArgs)

        Dim D As Single = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Dc
        Dim R As Single = 0.075
        Dim Num_Ref_Long As String = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).N_Barra_Long
        Dim Cant_Ref_Long As Single = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Cant_Barras_Long
        Dim Op_Hueca As String = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Opcion_Hueca
        Dim Esp_Anillo As Single = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Esp_Anillo
        Dim cuantia As Single = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Cuantia

        Dim g As Graphics = e.Graphics
        pictureBox4.BackColor = Color.White
        Dim Rb As Double = (D / 2) - R
        Dim Ac = AreaRefuerzo(Num_Ref_Long)
        Dim Db = DiametroRefuerzo(Num_Ref_Long)
        Dim Ag As Double = Math.PI * (D * 1000 / 2) ^ 2
        If Op_Hueca = "Si" Then
            Dim D2 As Single = D - 2 * Esp_Anillo
            Ag = Math.PI * (D ^ 2 - D2 ^ 2) / 4
        End If

        Dim letra As New Font("Arial", 11, FontStyle.Regular, GraphicsUnit.Pixel)
        Dim corB As New SolidBrush(Color.Black)
        g.DrawString(Convert.ToString("ρ=" & cuantia), letra, corB, New PointF(245, 185))
        Dim Esc As Double = 190 / D
        Dim DEsc As Integer = D * Esc
        Dim DbEsc As Integer = Db * Esc
        Dim ancho As Double = Panel2.Width
        Dim alto As Double = Panel2.Height
        Dim solidBruh As New SolidBrush(Color.FromArgb(121, 121, 121))
        Dim cor As New SolidBrush(Color.FromArgb(210, 210, 210))
        Dim pen As New Pen(Color.FromArgb(21, 21, 21), 2)
        Dim pen1 As New Pen(Color.FromArgb(21, 21, 21))
        g.DrawEllipse(pen, Convert.ToInt32(148.5 - DEsc / 2), Convert.ToInt32(102 - DEsc / 2), DEsc, DEsc)
        g.FillEllipse(cor, Convert.ToInt32(148.5 - DEsc / 2), Convert.ToInt32(102 - DEsc / 2), DEsc, DEsc)
        If Op_Hueca = "Si" Then
            Dim D2 As Single = (D - 2 * Convert.ToSingle(T_Espesor.Text)) * Esc
            Dim pen2 As New SolidBrush(Color.White)
            g.DrawEllipse(pen, Convert.ToInt32(148.5 - D2 / 2), Convert.ToInt32(102 - D2 / 2), D2, D2)
            g.FillEllipse(pen2, Convert.ToInt32(148.5 - D2 / 2), Convert.ToInt32(102 - D2 / 2), D2, D2)
        End If
        Dim Beta As Double
        Dim X As Double
        Dim Y As Double
        For i = 1 To Cant_Ref_Long
            Beta = (360 / Cant_Ref_Long) * i
            Y = 102 - (Math.Sin(Beta * Math.PI / 180) * Rb * Esc) - DbEsc / 2
            X = 148.5 + (Math.Cos(Beta * Math.PI / 180) * Rb * Esc) - DbEsc / 2
            g.FillEllipse(solidBruh, Convert.ToInt32(X), Convert.ToInt32(Y), DbEsc, DbEsc)
            g.DrawEllipse(pen1, Convert.ToInt32(X), Convert.ToInt32(Y), DbEsc, DbEsc)
        Next
    End Sub
    '-------------------------- EXPORTAR RESUMEN A EXCEL --------------------------
    Public Sub DatosAExcelToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles Exportar_Excel.Click
        If Not ConfirmarResultadosViejos() Then Return
        Me.Cursor = Cursors.WaitCursor
        Dim Archivo As String = "Revisión"
        Dim appXL As Microsoft.Office.Interop.Excel.Application = Nothing

        Try
            Dim c As Color = Color.FromArgb(200, 200, 200)
            Dim c1 As Color = Color.FromArgb(220, 220, 220)
            appXL = New Microsoft.Office.Interop.Excel.Application
            Dim wbXL As Excel.Workbook
            'Dim shXL As Excel.Worksheet
            Dim shxl4 As Excel.Worksheet
            Dim shXL3 As Excel.Worksheet
            wbXL = appXL.Workbooks.Add()
            Dim indice As Integer = 2
            'Dim objExcelChart As Excel.Chart
            'Dim objRange As Excel.Range
            '---------------------------- Exportar Datos en la hoja 1 - (DIAGRAMA DE INTERACCIÓN) -----------------------------
            'appXL = CreateObject("Excel.Application")
            'appXL.Visible = False

            'shXL = wbXL.Sheets("Hoja1")
            'shXL.Name = "Diagrama de Interacción"
            'shXL.Range("A1:K1").Font.Bold = True
            'shXL.Range("A1:K1").Font.Size = 11
            'shXL.Range("A2:D1000").Font.Size = 10
            'shXL.Range("A1:D1000").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
            'shXL.Range("A1:D1").Interior.Color = c
            'shXL.Cells(1, 1) = "Mn (kN.m)"
            'shXL.Cells(1, 2) = "Pn (kN)"
            'shXL.Cells(1, 3) = "φMn (kN.m)"
            'shXL.Cells(1, 4) = "φPn (kN)"
            'For i = 1 To TablaDI.Rows.Count() - 1
            '    shXL.Cells(i + 1, 1) = TablaDI.Rows(i - 1).Cells(1).Value
            '    shXL.Cells(i + 1, 2) = TablaDI.Rows(i - 1).Cells(0).Value
            '    shXL.Cells(i + 1, 3) = TablaDI.Rows(i - 1).Cells(3).Value
            '    shXL.Cells(i + 1, 4) = TablaDI.Rows(i - 1).Cells(2).Value
            'Next

            'shXL.Range("F1:F4").Font.Bold = True
            'shXL.Range("A1:H1000").Font.Name = "Arial"
            'shXL.Range("F1:F4").Font.Size = 11
            'shXL.Range("G1:H1").Font.Bold = True
            'shXL.Range("G1:H1").Font.Size = 11
            'shXL.Range("G2:H4").Font.Size = 11
            'shXL.Range("F1:H4").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
            'shXL.Columns("F").ColumnWidth = 21
            'shXL.Range("A:D").ColumnWidth = 15
            'shXL.Range("G:H").ColumnWidth = 48
            'shXL.PageSetup.Application.ActiveWindow.DisplayGridlines = False

            ''--------------------------- Graficar Diagrama de Interacción ----------------------------
            'Dim xlCharts As Excel.ChartObjects
            'Dim MyChart As Excel.ChartObject
            'xlCharts = shXL.ChartObjects
            'MyChart = xlCharts.Add(390, 75, 595.14, 340.08)
            'objExcelChart = MyChart.Chart
            'objExcelChart.ChartType = Excel.XlChartType.xlXYScatterSmoothNoMarkers
            'objRange = shXL.Range("C1:D600")
            'objExcelChart.SetSourceData(objRange)

            '---------------------------- Exportar Datos en la hoja 2 - (RESUMEN Proyecto.Elementos) -----------------------------
            If OpcionPila.Checked = True Then
                Archivo = "RevisiónPilas"
                shxl4 = wbXL.Sheets.Add()
                shxl4 = wbXL.Sheets("Hoja2")
                Dim numfilas = TablaRevi.Rows.Count() - 1
                shxl4.Name = "Revisión Capacidad"
                shxl4.Range("A1:K1").Merge(True)
                shxl4.Cells(1, 1) = "REVISIÓN CAPACIDAD DEL ELEMENTO"
                shxl4.Range("A1:K2").Font.Bold = True
                shxl4.Range("A1:K2").Interior.Color = c
                shxl4.Range("A1:K100").Font.Name = "Arial"
                shxl4.Range("A1:K1").Font.Size = 11
                shxl4.Range("A2:K100").Font.Size = 10
                shxl4.Range("A1:K100").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
                shxl4.Range("A:K").ColumnWidth = 25
                For j = 0 To numfilas - 1
                    For i = 13 To 22
                        shxl4.Cells(2, i - 11) = TablaRevi.Columns(i).HeaderText
                        shxl4.Cells(j + 3, i - 11) = TablaRevi.Rows(j).Cells(i).Value
                        shxl4.Cells(2, 1) = TablaRevi.Columns(0).HeaderText
                        shxl4.Cells(j + 3, 1) = TablaRevi.Rows(j).Cells(0).Value
                    Next
                    AplicarSemaforoCD(shxl4, "F" & 3 + j, TablaRevi.Rows(j).Cells(17).Value)
                    AplicarSemaforoCD(shxl4, "J" & 3 + j, TablaRevi.Rows(j).Cells(21).Value)
                    AplicarSemaforoCD(shxl4, "K" & 3 + j, TablaRevi.Rows(j).Cells(22).Value)
                Next

                shxl4.PageSetup.Application.ActiveWindow.DisplayGridlines = False

                Dim shXL2 As Excel.Worksheet
                shXL2 = wbXL.Sheets.Add()
                shXL2 = wbXL.Sheets("Hoja3")
                shXL2.Name = "Revisión Suelo-Estructura"
                shXL2.Range("A1:E1").Merge(True)
                shXL2.Cells(1, 1) = "REVISIÓN INTERACCIÓN SUELO - ESTRUCTURA"
                shXL2.Range("A1:E100").Font.Name = "Arial"
                shXL2.Range("A1:E2").Font.Bold = True
                shXL2.Range("A1:E1").Font.Size = 11
                shXL2.Range("A2:E100").Font.Size = 10
                shXL2.Range("A1:E2").Interior.Color = c
                shXL2.Range("A1:E100").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
                shXL2.Range("A:E").ColumnWidth = 30
                shXL2.PageSetup.Application.ActiveWindow.DisplayGridlines = False
                For j = 0 To numfilas - 1
                    For i = 11 To 14
                        shXL2.Cells(2, i - 9) = TablaRevi.Columns(i).HeaderText
                        shXL2.Cells(j + 3, i - 9) = TablaRevi.Rows(j).Cells(i).Value
                        shXL2.Cells(2, 1) = TablaRevi.Columns(0).HeaderText
                        shXL2.Cells(j + 3, 1) = TablaRevi.Rows(j).Cells(0).Value
                    Next
                    AplicarSemaforoCD(shXL2, "D" & 3 + j, TablaRevi.Rows(j).Cells(13).Value)
                    AplicarSemaforoCD(shXL2, "E" & 3 + j, TablaRevi.Rows(j).Cells(14).Value)
                Next

                Dim shXL5 As Excel.Worksheet
                shXL5 = wbXL.Sheets.Add()
                shXL5 = wbXL.Sheets("Hoja4")
                shXL5.Name = "Revisión Carga Axial"
                shXL5.Range("A1:K1").Merge(True)
                shXL5.Cells(1, 1) = "REVISIÓN CARGA AXIAL EN EL ELEMENTO"
                shXL5.Range("A1:K100").Font.Name = "Arial"
                shXL5.Range("A1:K2").Font.Bold = True
                shXL5.Range("A1:K1").Font.Size = 11
                shXL5.Range("A2:K100").Font.Size = 10
                shXL5.Range("A1:K2").Interior.Color = c
                shXL5.Range("A1:K100").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
                shXL5.Range("A:K").ColumnWidth = 15
                shXL5.PageSetup.Application.ActiveWindow.DisplayGridlines = False
                For j = 0 To numfilas - 1
                    For i = 0 To 10
                        shXL5.Cells(2, i + 1) = TablaRevi.Columns(i).HeaderText
                        shXL5.Cells(j + 3, i + 1) = TablaRevi.Rows(j).Cells(i).Value
                    Next
                    AplicarSemaforoCD(shXL5, "G" & 3 + j, TablaRevi.Rows(j).Cells(6).Value)
                    AplicarSemaforoCD(shXL5, "H" & 3 + j, TablaRevi.Rows(j).Cells(7).Value)
                    AplicarSemaforoCD(shXL5, "I" & 3 + j, TablaRevi.Rows(j).Cells(8).Value)
                    AplicarSemaforoCD(shXL5, "J" & 3 + j, TablaRevi.Rows(j).Cells(9).Value)
                    AplicarSemaforoCD(shXL5, "K" & 3 + j, TablaRevi.Rows(j).Cells(10).Value)
                Next
            End If
            '--------------------------- Imprimir resumen de Datos ----------------------------
            shXL3 = wbXL.Sheets.Add()
            If OpcionPila.Checked = True Then
                shXL3 = wbXL.Sheets("Hoja5")
            Else
                shXL3 = wbXL.Sheets("Hoja3")
            End If
            shXL3.Name = "Resumen de Datos"
            shXL3.Range("A1:F1").Merge(True)
            shXL3.Range("A1:F2").Font.Bold = True

            shXL3.Range("A1:F1").Interior.Color = c
            shXL3.Range("A2:F2").Interior.Color = c1

            shXL3.Range("A1:K50").Font.Name = "Arial"
            shXL3.Range("A1:K50").Font.Size = 11
            shXL3.Range("A1:K100").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter

            shXL3.Cells(1, 1) = "Análisis de Sección Circular"

            shXL3.Cells(2, 1) = "Elementos"
            shXL3.Cells(2, 2) = "Df (m)"
            shXL3.Cells(2, 3) = "Dc (m)"
            shXL3.Cells(2, 4) = "Diametro de Barra"
            shXL3.Cells(2, 5) = "Cantidad de Barras"
            shXL3.Cells(2, 6) = "f'c (MPa)"

            For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Count - 1
                shXL3.Cells(3 + i, 1) = Proyecto.Elementos.Pilas.ListaElementos(i).Name_Elemento
                shXL3.Cells(3 + i, 2) = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Df, 2)
                shXL3.Cells(3 + i, 3) = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Dc, 2)
                shXL3.Cells(3 + i, 4) = Proyecto.Elementos.Pilas.ListaElementos(i).N_Barra_Long
                shXL3.Cells(3 + i, 5) = Proyecto.Elementos.Pilas.ListaElementos(i).Cant_Barras_Long
                shXL3.Cells(3 + i, 6) = Proyecto.Elementos.Pilas.ListaElementos(i).fc

                shXL3.Range("A" & i + 3).BorderAround2(1, 2, 2, Color.FromArgb(210, 210, 210))
                shXL3.Range("B" & i + 3).BorderAround2(1, 2, 2, Color.FromArgb(210, 210, 210))
                shXL3.Range("C" & i + 3).BorderAround2(1, 2, 2, Color.FromArgb(210, 210, 210))
                shXL3.Range("D" & i + 3).BorderAround2(1, 2, 2, Color.FromArgb(210, 210, 210))
                shXL3.Range("E" & i + 3).BorderAround2(1, 2, 2, Color.FromArgb(210, 210, 210))
                shXL3.Range("F" & i + 3).BorderAround2(1, 2, 2, Color.FromArgb(210, 210, 210))
            Next

            shXL3.Range("A:F").ColumnWidth = 15

            shXL3.PageSetup.Application.ActiveWindow.DisplayGridlines = False

            Dim saveFileDialog1 As New SaveFileDialog()
            saveFileDialog1.Title = "Guardar documento Excel"
            saveFileDialog1.Filter = "Excel File|*.xlsx"
            saveFileDialog1.FileName = Convert.ToString(Archivo & "_Proyecto.Elementos -" & PagInfoGeneral.NameProject.Text)
            If saveFileDialog1.ShowDialog() <> DialogResult.OK OrElse String.IsNullOrWhiteSpace(saveFileDialog1.FileName) Then
                Return
            End If
            wbXL.SaveAs(saveFileDialog1.FileName)
            System.Diagnostics.Process.Start(saveFileDialog1.FileName)
        Catch ex As Exception
            Logger.Error(ex, "Form_01_PagPilas.DatosAExcelToolStripMenuItem_Click")
            MessageBox.Show("Error al exportar los datos a Excel." & Environment.NewLine & Environment.NewLine & ex.Message,
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            ' Cierra Excel en todos los caminos (guardado, cancelado o error): antes, un
            ' error a mitad de la exportación dejaba un EXCEL.EXE huérfano.
            If appXL IsNot Nothing Then
                appXL.DisplayAlerts = False
                appXL.Workbooks.Close()
                appXL.Quit()
                System.Runtime.InteropServices.Marshal.ReleaseComObject(appXL)
                GC.Collect()
            End If
            Cursor = Cursors.Arrow
        End Try
    End Sub

    ' AsignarCD con guionSinDato:=True escribe "—" en los chequeos que no aplican
    ' (p. ej. tracción sin combinaciones de tracción). Convert.ToSingle("—") lanza
    ' FormatException y el export aborta. Si no parsea, se deja la celda sin pintar.
    Private Shared Sub AplicarSemaforoCD(sh As Excel.Worksheet, rng As String, raw As Object)
        Dim txt = Convert.ToString(raw)
        Dim val As Single
        If Not Single.TryParse(txt, val) _
           AndAlso Not Single.TryParse(txt, Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, val) Then
            Return
        End If
        If val >= UMBRAL_CD Then
            sh.Range(rng).Font.Color = Color.FromArgb(0, 97, 0)
            sh.Range(rng).Interior.Color = Color.FromArgb(198, 239, 206)
        Else
            sh.Range(rng).Font.Color = Color.FromArgb(156, 0, 6)
            sh.Range(rng).Interior.Color = Color.FromArgb(255, 199, 206)
        End If
    End Sub

    '---------------------- LLAMAR Y LLENAR CADA DATAGRIDVIEW CON LAS TABLAS DE EXCEL -------------------------------
    Private Sub TipoFrameToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles Importar_Frame.Click
        Proyecto.Elementos.Pilas.Opcion_Elemento = "Frame"
        AbrirImportarExcel()
    End Sub
    Private Sub TipoPuntoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles Importar_Puntos.Click
        Proyecto.Elementos.Pilas.Opcion_Elemento = "Punto"
        AbrirImportarExcel()
    End Sub
    Private Sub TipoPierToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles Importar_Pier.Click
        Proyecto.Elementos.Pilas.Opcion_Elemento = "Pier"
        AbrirImportarExcel()
    End Sub

    Private Sub SeccionC_Resize(sender As Object, e As EventArgs) Handles Me.Resize
        Try
            pictureBox4.Location = New Point(Panel2.Width / 2 - pictureBox4.Width / 2, 11)
        Catch ex As Exception

        End Try
    End Sub
    Private Sub ComboElementos_SelectedIndexChanged(sender As Object, e As EventArgs) Handles ComboElementos.SelectedIndexChanged
        Try
            TablaDI.Rows.Clear()

            ResumenDI.Rows.Clear()
            ResumenDI.Rows.Add()
            ResumenDI.Rows.Add()

            Dim series As New Series
            Dim Serie2 As New Series
            Dim Demandas As New Series
            Grafica1.Series.Clear()
            Grafica1.Series.Add(series)
            Grafica1.Series.Add(Serie2)
            Grafica1.Series.Add(Demandas)
            Grafica1.ChartAreas(0).BackColor = Color.White
            Grafica1.Location = New Point(10, 250)
            Grafica1.Size = New Size(Panel2.Width - 25, Panel2.Height - 250)
            Grafica1.Visible = True
            series.ChartType = SeriesChartType.Spline
            Serie2.ChartType = SeriesChartType.Spline
            Demandas.ChartType = SeriesChartType.Point
            Demandas.MarkerStyle = MarkerStyle.Circle
            series.BorderWidth = 2
            Serie2.BorderWidth = 2
            Serie2.Color = Color.Gray
            series.Color = Color.Orange
            Demandas.Color = Color.Black
            Demandas.BorderWidth = 2

            Dim Mm As Integer = 0

            For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiMn.Count - 1
                series.Points.AddXY(Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiMn(i), Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiPn(i))
                Serie2.Points.AddXY(Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_Mn(i), Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_Pn(i))
                TablaDI.Rows.Add(Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_Pn(i), Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_Mn(i), Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiPn(i), Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiMn(i))
                If Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiMn.Max = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiMn(i) Then
                    Mm = i
                End If
            Next

            For fi = 0 To Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_MU.Count - 1
                Demandas.Points.AddXY(Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_MU(fi), Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_PU(fi))
            Next

            ResumenDI.Rows(0).Cells(0).Value = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiPn.Max
            ResumenDI.Rows(0).Cells(1).Value = 0

            ResumenDI.Rows(1).Cells(0).Value = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiPn(Mm)
            ResumenDI.Rows(1).Cells(1).Value = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiMn.Max

            ResumenDI.Rows(2).Cells(0).Value = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text).Matriz_DI_PhiPn.Min
            ResumenDI.Rows(2).Cells(1).Value = 0

            Panel2.Controls.Add(pictureBox4)
            pictureBox4.Refresh()
            pictureBox4.Size = New Size(297, 204)
            pictureBox4.Location = New Point(Panel2.Width / 2 - pictureBox4.Width / 2, 11)
            AddHandler pictureBox4.Paint, AddressOf PictureBox4_Paint

            Dim Pila As Elemento_Pila = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Elemento = ComboElementos.Text)
            Diametro.Text = Pila.Df
            Dc.Text = Pila.Dc
            NumRLong.Text = Pila.Cant_Barras_Long
            RefuerzoLong.Text = Pila.N_Barra_Long

        Catch ex As Exception

        End Try
    End Sub
    Private Sub RefuerzoLong_SelectedIndexChanged(sender As Object, e As EventArgs) Handles RefuerzoLong.SelectedIndexChanged
        Try
            If RefuerzoLong.Text <> "Usuario" Then
                AreaLongitudinal.Text = AreaRefuerzo(RefuerzoLong.Text)
            Else
                AreaLongitudinal.Text = 199
            End If
        Catch ex As Exception

        End Try
    End Sub
    Private Sub Op_Seccion_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Op_Seccion.SelectedIndexChanged
        Try
            If Op_Seccion.Text = "Maciza" Then
                T_Espesor.ReadOnly = True
            Else
                T_Espesor.ReadOnly = False
            End If


            'If Op_Seccion.Text = "Maciza" Then
            '    GroupBox1.Size = New Size(285, 110)
            '    Label3.Top = 53
            '    Recubrimiento.Top = 50
            '    Label5.Top = 53
            '    Label11.Top = 81
            '    Dc.Top = 78
            '    Label12.Top = 81
            '    Label16.Top = 109
            '    T_Espesor.Top = 106
            '    Label15.Top = 109

            '    Label16.Visible = False
            '    T_Espesor.Visible = False
            '    Label15.Visible = False
            '    GroupBox1.Location = New Point(10, GroupBox4.Top + GroupBox4.Height + 10)
            '    GroupBox2.Location = New Point(10, GroupBox1.Top + GroupBox1.Height + 10)
            '    GroupBox6.Location = New Point(10, GroupBox2.Top + GroupBox2.Height + 10)
            'Else

            '    Label3.Top = 81
            '    Recubrimiento.Top = 78
            '    Label5.Top = 81

            '    Label11.Top = 109
            '    Dc.Top = 106
            '    Label12.Top = 109

            '    Label16.Top = 53
            '    T_Espesor.Top = 50
            '    Label15.Top = 53

            '    Label16.Visible = True
            '    T_Espesor.Visible = True
            '    Label15.Visible = True

            '    GroupBox1.Size = New Size(285, 140)
            '    GroupBox1.Location = New Point(10, GroupBox4.Top + GroupBox4.Height + 10)
            '    GroupBox2.Location = New Point(10, GroupBox1.Top + GroupBox1.Height + 10)
            '    GroupBox6.Location = New Point(10, GroupBox2.Top + GroupBox2.Height + 10)

            'End If
        Catch ex As Exception

        End Try
    End Sub

    Public Sub SaveAs(ByVal Objeto As Object)
        Try
            Dim dlg As New SaveFileDialog
            dlg.Filter = "Archivo|*.esm"
            dlg.Title = "Guardar Archivo"
            dlg.FileName = "Proyecto - " & If(Proyecto.Info?.Nombre, "ARCO")
            If dlg.ShowDialog() <> DialogResult.OK Then Exit Sub
            Proyecto.Ruta = Path.GetFullPath(dlg.FileName)
            Form_00_PaginaPrincipal.proyecto = Proyecto
            Funciones_Programa.Serializar(dlg.FileName, Objeto)
            _hayCambiosPilas = False
            _ultimoGuardadoPilas = DateTime.Now
            MessageBox.Show("El archivo se guardó correctamente.", "Guardar Como",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            MessageBox.Show("Error al guardar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Public Sub Open()
        Dim dlg As New OpenFileDialog
        dlg.Filter = "Archivo|*.esm"
        dlg.Title = "Abrir Archivo"
        If dlg.ShowDialog() <> DialogResult.OK Then Exit Sub

        Try
            Proyecto = Funciones_Programa.DeSerializar(Of Proyecto)(dlg.FileName)
        Catch
            Try
                Dim elementos = Funciones_Programa.DeSerializar(Of cElementos)(dlg.FileName)
                Proyecto = New Proyecto()
                Proyecto.Elementos = elementos
            Catch ex As Exception
                MessageBox.Show("No se pudo abrir el archivo." & vbCrLf & ex.Message,
                                "Error al abrir", MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End Try
        End Try

        Proyecto.Ruta = dlg.FileName
        Form_00_PaginaPrincipal.proyecto = Proyecto
        Form_00_PaginaPrincipal.SincronizarModulos()
        _hayCambiosPilas = False

        BorrarDatos()
        Rellenar()
        Form_01_00_PagInfoPilas.Show()
        Tabla_ResumenVisual.Visible = True
        Label20.Visible = True
        ResumenDI.Visible = True
        VerToolStripMenuItem.Enabled = True
        ExportarToolStripMenuItem.Enabled = True
    End Sub

    Private Sub GuardarToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles Save_Pilas.Click
        If String.IsNullOrEmpty(Proyecto.Ruta) Then
            SaveAs(Proyecto)
        Else
            Try
                Funciones_Programa.Serializar(Proyecto.Ruta, Proyecto)
                _hayCambiosPilas = False
                _ultimoGuardadoPilas = DateTime.Now
                MessageBox.Show("El archivo se guardó correctamente.", "Guardar",
                                MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Error al guardar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End If
    End Sub
    Private Sub GuardarComoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles SaveAs_Pilas.Click
        SaveAs(Proyecto)
    End Sub
    Private Sub AbrirToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles Open_Pilas.Click
        Open()
    End Sub

    Public Sub Rellenar()
        TablaRevi.Columns(1).HeaderText = "Ps Estática [kN]"
        TablaRevi.Columns(2).HeaderText = "Ps Dinámica [kN]"
        TablaRevi.Columns(3).HeaderText = "Pu Estática [kN]"
        TablaRevi.Columns(4).HeaderText = "Pu Dinámica [kN]"
        TablaRevi.Columns(5).HeaderText = "Pu Tracción [kN] (− = tracción)"
        TablaRevi.Columns(6).HeaderText = "Chequeo 1 (Ps E)"
        TablaRevi.Columns(7).HeaderText = "Chequeo 2 (Ps D)"
        TablaRevi.Columns(8).HeaderText = "Chequeo 3 (Pu E)"
        TablaRevi.Columns(9).HeaderText = "Chequeo 4 (Pu D)"
        TablaRevi.Columns(10).HeaderText = "Chequeo 5 (Pu T)"
        TablaRevi.Columns(11).HeaderText = "σ Transmitido Estático [kN/m2]"
        TablaRevi.Columns(12).HeaderText = "σ Transmitido Dinámico [kN/m2]"
        TablaRevi.Columns(13).HeaderText = "Q Total / Ps Est. (C/D)"
        TablaRevi.Columns(14).HeaderText = "Q Total / Ps Din. (C/D)"
        TablaRevi.Columns(15).HeaderText = "φVn [kN]"
        TablaRevi.Columns(16).HeaderText = "Vu [kN]"
        TablaRevi.Columns(17).HeaderText = "φVn/Vu"
        TablaRevi.Columns(18).HeaderText = "Cortante (resultante)"
        TablaRevi.Columns(19).Visible = False   ' un solo veredicto: la resultante de V2 y V3
        TablaRevi.Columns(20).HeaderText = "ρ Col [%]"
        TablaRevi.Columns(21).HeaderText = "Capacidad/Demanda (Cortes)"
        TablaRevi.Columns(22).HeaderText = "Capacidad/Demanda (Recta)"

        For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Count() - 1
            TablaRevi.Rows.Add()
            Tabla_ResumenVisual.Rows.Add()
            ComboElementos.Items.Add(Proyecto.Elementos.Pilas.ListaElementos(i).Name_Elemento)
            Form_01_00_PagInfoPilas.Tabla_Elementos.Rows.Add()
        Next

        For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Count() - 1
            Dim p = Proyecto.Elementos.Pilas.ListaElementos(i)

            ' ── TablaRevi ───────────────────────────────────────────────────
            TablaRevi.Rows(i).Cells(0).Value = p.Name_Elemento
            TablaRevi.Rows(i).Cells(1).Value = Math.Round(p.Ps_Estatica, 2)
            TablaRevi.Rows(i).Cells(2).Value = Math.Round(p.Ps_Dinamica, 2)
            TablaRevi.Rows(i).Cells(3).Value = Math.Round(p.Pu_Estatica, 2)
            TablaRevi.Rows(i).Cells(4).Value = Math.Round(p.Pu_Dinamica, 2)
            TablaRevi.Rows(i).Cells(5).Value = Math.Round(p.P_Traccion, 2)
            ' Igual que en Form_01_00_PagInfoPilas: C/D = 0 es "no aplica", se escribe
            ' "—" y no se pinta de rojo.
            ReporteGridHelpers.AsignarCD(TablaRevi.Rows(i).Cells(6), p.Check1_PsE, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(TablaRevi.Rows(i).Cells(7), p.Check2_PsD, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(TablaRevi.Rows(i).Cells(8), p.Check3_PuE, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(TablaRevi.Rows(i).Cells(9), p.Check4_PuD, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(TablaRevi.Rows(i).Cells(10), p.Check5_PuT, guionSinDato:=True)
            TablaRevi.Rows(i).Cells(11).Value = Math.Round(p.EsfE_Trans, 2)
            TablaRevi.Rows(i).Cells(12).Value = Math.Round(p.EsfD_Trans, 2)
            TablaRevi.Rows(i).Cells(13).Value = Math.Round(p.Relacion_EsfE, 2)
            TablaRevi.Rows(i).Cells(14).Value = Math.Round(p.Relacion_EsfD, 2)
            TablaRevi.Rows(i).Cells(15).Value = Math.Round(p.Vn, 2)
            TablaRevi.Rows(i).Cells(16).Value = Math.Round(p.Vu, 2)
            TablaRevi.Rows(i).Cells(17).Value = Math.Round(p.FactorShear, 2)
            TablaRevi.Rows(i).Cells(18).Value = p.Check_V2
            TablaRevi.Rows(i).Cells(19).Value = p.Check_V3
            TablaRevi.Rows(i).Cells(20).Value = p.Cuantia
            TablaRevi.Rows(i).Cells(21).Value = Math.Round(p.F_CortesH_Efectivo, 2)
            TablaRevi.Rows(i).Cells(22).Value = Math.Round(p.F_Diagonal_Efectivo, 2)

            ' ── Tabla_Elementos (Form_01_00_PagInfoPilas) ───────────────────
            ' Col 0: Name_Label | 1: Nombre | 2: Df | 3: Dc | 4: L_Pila
            ' Col 5: Opcion_Hueca (ComboBox Si/No) | 6: Esp_Anillo
            ' Col 7: N_Barra_Long (ComboBox #2..#10) | 8: Área | 9: Cant | 10: fc
            Dim te = Form_01_00_PagInfoPilas.Tabla_Elementos.Rows(i)
            te.Cells(0).Value = p.Name_Label
            te.Cells(1).Value = p.Name_Elemento
            te.Cells(2).Value = p.Df
            te.Cells(3).Value = p.Dc
            te.Cells(4).Value = p.L_Pila
            te.Cells(5).Value = p.Opcion_Hueca
            te.Cells(6).Value = p.Esp_Anillo
            te.Cells(7).Value = p.N_Barra_Long
            te.Cells(8).Value = p.Acero_Long
            te.Cells(9).Value = p.Cant_Barras_Long
            te.Cells(10).Value = p.fc
        Next
        ' ── Tabla_ResumenVisual con colores (igual que Button1_Click) ──────────────
        For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Count() - 1
            Dim p = Proyecto.Elementos.Pilas.ListaElementos(i)

            ' Color coding TablaRevi — desde 11: los chequeos 1..5 (columnas 6..10) ya
            ' los pintó AsignarCD, con su "—" para los que no aplican.
            For j = 11 To 22
                If j <> 11 And j <> 12 And j <> 15 And j <> 16 And j <> 18 And j <> 19 And j <> 20 Then
                    Dim v As Object = TablaRevi.Rows(i).Cells(j).Value
                    Dim vd As Double = If(v Is Nothing, 0, Convert.ToDouble(v))
                    If vd >= UMBRAL_CD Then
                        TablaRevi.Rows(i).Cells(j).Style.BackColor = Color.FromArgb(198, 239, 206)
                        TablaRevi.Rows(i).Cells(j).Style.ForeColor = Color.FromArgb(0, 97, 0)
                    Else
                        TablaRevi.Rows(i).Cells(j).Style.BackColor = Color.FromArgb(255, 199, 206)
                        TablaRevi.Rows(i).Cells(j).Style.ForeColor = Color.FromArgb(156, 0, 6)
                    End If
                End If
            Next

            Tabla_ResumenVisual.Rows(i).Cells(0).Value = p.Name_Elemento

            Dim colorOk As Color = Color.FromArgb(198, 239, 206)
            Dim colorOkFG As Color = Color.FromArgb(0, 97, 0)
            Dim colorFail As Color = Color.FromArgb(255, 199, 206)
            Dim colorFailFG As Color = Color.FromArgb(156, 0, 6)

            ' Col 1: Cargas — los cinco chequeos que apliquen, tracción incluida.
            If CumpleEsfuerzos(p) Then
                Tabla_ResumenVisual.Rows(i).Cells(1).Value = "Ok"
                Tabla_ResumenVisual.Rows(i).Cells(1).Style.BackColor = colorOk
                Tabla_ResumenVisual.Rows(i).Cells(1).Style.ForeColor = colorOkFG
            Else
                Tabla_ResumenVisual.Rows(i).Cells(1).Value = "Revisar"
                Tabla_ResumenVisual.Rows(i).Cells(1).Style.BackColor = colorFail
                Tabla_ResumenVisual.Rows(i).Cells(1).Style.ForeColor = colorFailFG
            End If
            ' Col 2: Suelo
            If p.Relacion_EsfD >= 0.9 And p.Relacion_EsfE >= 0.9 Then
                Tabla_ResumenVisual.Rows(i).Cells(2).Value = "Ok"
                Tabla_ResumenVisual.Rows(i).Cells(2).Style.BackColor = colorOk
                Tabla_ResumenVisual.Rows(i).Cells(2).Style.ForeColor = colorOkFG
            Else
                Tabla_ResumenVisual.Rows(i).Cells(2).Value = "Revisar"
                Tabla_ResumenVisual.Rows(i).Cells(2).Style.BackColor = colorFail
                Tabla_ResumenVisual.Rows(i).Cells(2).Style.ForeColor = colorFailFG
            End If
            ' Col 3: Cortante
            If p.FactorShear >= 0.9 Then
                Tabla_ResumenVisual.Rows(i).Cells(3).Value = "Ok"
                Tabla_ResumenVisual.Rows(i).Cells(3).Style.BackColor = colorOk
                Tabla_ResumenVisual.Rows(i).Cells(3).Style.ForeColor = colorOkFG
            Else
                Tabla_ResumenVisual.Rows(i).Cells(3).Value = "Revisar"
                Tabla_ResumenVisual.Rows(i).Cells(3).Style.BackColor = colorFail
                Tabla_ResumenVisual.Rows(i).Cells(3).Style.ForeColor = colorFailFG
            End If
            ' Col 4: Interacción
            If p.F_CortesH_Efectivo >= 0.9 And p.F_Diagonal_Efectivo >= 0.9 Then
                Tabla_ResumenVisual.Rows(i).Cells(4).Value = "Ok"
                Tabla_ResumenVisual.Rows(i).Cells(4).Style.BackColor = colorOk
                Tabla_ResumenVisual.Rows(i).Cells(4).Style.ForeColor = colorOkFG
            Else
                Tabla_ResumenVisual.Rows(i).Cells(4).Value = "Revisar"
                Tabla_ResumenVisual.Rows(i).Cells(4).Style.BackColor = colorFail
                Tabla_ResumenVisual.Rows(i).Cells(4).Style.ForeColor = colorFailFG
            End If
        Next

        ' ── Recalcular matrices DI para proyectos guardados sin ellas ───────────
        For Each p In Proyecto.Elementos.Pilas.ListaElementos
            If (p.Matriz_DI_PhiPn Is Nothing OrElse p.Matriz_DI_PhiPn.Count = 0) AndAlso
               Not String.IsNullOrEmpty(p.N_Barra_Long) Then
                PilaService.CalcularDIyFlexo(p, Proyecto.Elementos.Pilas)
            End If
        Next

        ComboElementos.Text = Proyecto.Elementos.Pilas.ListaElementos(0).Name_Elemento
        ComboElementos.Visible = True

        EadmEst.Text = Proyecto.Elementos.Pilas.Esf_Adm_Est
        EadmDin.Text = Proyecto.Elementos.Pilas.Esf_Adm_Din
        Esf_Friccion.Text = Proyecto.Elementos.Pilas.Esf_Frccion

    End Sub
    Public Sub BorrarDatos()
        TablaRevi.Rows.Clear()
        Tabla_ResumenVisual.Rows.Clear()
        Form_01_00_PagInfoPilas.Tabla_Elementos.Rows.Clear()

    End Sub

    '------------------------ FUNCIONES PARA CONECTAR DATAGRIVIEW A TABLAS DE EXCEL ---------------------------- 
    '-------------------------- IMPORTAR CARGAS DE SERVICIO DE EXCEL --------------------------
    Public Function ImportExcellToDataGridView_CServicio(ByRef path As String, ByVal Datagrid As DataGridView)
        Try
            Me.Cursor = Cursors.WaitCursor
            Dim Ds As New DataSet
            Dim Da As New OleDbDataAdapter
            Dim Dt As New DataTable
            Dim stConexion As String = ("Provider=Microsoft.ACE.OLEDB.12.0;Data Source=" & (path & ";Extended Properties='Excel 12.0 Xml;HDR=YES;IMEX=1;';"))
            Dim cnConex As New OleDbConnection(stConexion)
            Dim Cmd As New OleDbCommand("Select * From [CargasServicio$]")
            cnConex.Open()
            Cmd.Connection = cnConex
            Da.SelectCommand = Cmd
            Da.Fill(Ds)
            Dt = Ds.Tables(0)
            Datagrid.Columns.Clear()
            Datagrid.DataSource = Dt
            cnConex.Close()
        Catch ex As Exception
            MsgBox(ex.Message, MsgBoxStyle.Critical, "Error")
        Finally
            Me.Cursor = Cursors.Arrow
        End Try
        Return True
    End Function
    '-------------------------- IMPORTAR CARGAS ÚLTIMAS DE EXCEL --------------------------
    Public Function ImportExcellToDataGridView_CUltimas(ByRef path As String, ByVal Datagrid As DataGridView)
        Try
            Me.Cursor = Cursors.WaitCursor
            Dim Ds As New DataSet
            Dim Da As New OleDbDataAdapter
            Dim Dt As New DataTable
            Dim stConexion As String = ("Provider=Microsoft.ACE.OLEDB.12.0;Data Source=" & (path & ";Extended Properties='Excel 12.0 Xml;HDR=YES;IMEX=1;';"))
            Dim cnConex As New OleDbConnection(stConexion)
            Dim Cmd As New OleDbCommand("Select * From [CargasUltimas$]")
            cnConex.Open()
            Cmd.Connection = cnConex
            Da.SelectCommand = Cmd
            Da.Fill(Ds)
            Dt = Ds.Tables(0)
            Datagrid.Columns.Clear()
            Datagrid.DataSource = Dt
            cnConex.Close()
        Catch ex As Exception
            MsgBox(ex.Message, MsgBoxStyle.Critical, "Error")
        Finally
            Me.Cursor = Cursors.Arrow
        End Try
        Return True
    End Function

    Private Sub ActualizarDemandasToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ActualizarDemandasToolStripMenuItem.Click
        If Proyecto.Elementos.Pilas Is Nothing OrElse
           Proyecto.Elementos.Pilas.ListaElementos Is Nothing OrElse
           Proyecto.Elementos.Pilas.ListaElementos.Count = 0 Then
            MsgBox("No hay pilas cargadas. Importe las pilas primero desde Importar → ETABS Frame + Pier.",
                   MsgBoxStyle.Exclamation)
            Return
        End If

        ' Pedir el Excel con las nuevas solicitaciones. El flujo lee tanto
        ' 'Joint Reactions' (pilas tipo Frame) como 'Pier Forces' (pilas tipo
        ' Pier), e INVIERTE el P de ETABS en los dos casos para dejar
        ' FZ positivo = compresión en toda la lista — así el Chequeo 5
        ' (tracción) solo se activa cuando realmente hay FZ_min negativo.
        Dim ofd As New OpenFileDialog() With {
            .Title = "Seleccionar archivo ETABS con las nuevas solicitaciones",
            .Filter = "Archivos Excel (*.xls;*.xlsx)|*.xls;*.xlsx|Todos (*.*)|*.*",
            .Multiselect = False}
        If ofd.ShowDialog() <> DialogResult.OK Then Return

        Me.Cursor = Cursors.WaitCursor
        Try
            ' DetectarCandidatosETABS lee Joint Reactions + Pier Forces y arma
            ' candidatos con sus Reactions ya con el convenio correcto. Nosotros
            ' no re-detectamos pilas: solo tomamos sus reacciones y reemplazamos.
            Dim candidatos = DetectarCandidatosETABS(ofd.FileName)
            If candidatos Is Nothing OrElse candidatos.Count = 0 Then
                MessageBox.Show("No se detectaron solicitaciones en el archivo." & vbCrLf &
                                "Verifique que contenga 'Joint Reactions' y/o 'Pier Forces'.",
                                "Sin solicitaciones", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If

            Dim nuevas As New List(Of cCombinacionPila)
            For Each cand In candidatos
                If cand.Reactions Is Nothing Then Continue For
                For Each rxn In cand.Reactions
                    rxn.X = cand.X : rxn.Y = cand.Y : rxn.Z = cand.Z
                    nuevas.Add(rxn)
                Next
            Next

            Proyecto.Elementos.Pilas.Reactions = nuevas
            Proyecto.Elementos.Pilas.Lista_Combinaciones =
                nuevas.Select(Function(r) r.LoadCase).
                       Where(Function(lc) Not String.IsNullOrWhiteSpace(lc)).
                       Distinct().OrderBy(Function(lc) lc).ToList()

            _hayCambiosPilas = True

            Dim nFrames = nuevas.Where(Function(r) r.SourceType = "Frame").
                                 Select(Function(r) r.JointLabel).Distinct().Count()
            Dim nPiers = nuevas.Where(Function(r) r.SourceType = "Pier").
                                Select(Function(r) r.JointLabel).Distinct().Count()
            MessageBox.Show(
                "Solicitaciones actualizadas." & vbCrLf & vbCrLf &
                "  - Pilas tipo Frame: " & nFrames & vbCrLf &
                "  - Pilas tipo Pier:  " & nPiers & vbCrLf &
                "  - Combinaciones:    " & Proyecto.Elementos.Pilas.Lista_Combinaciones.Count & vbCrLf & vbCrLf &
                "A continuación revise la clasificación de combinaciones (servicio/diseño/sísmicas/tracción).",
                "Demandas actualizadas", MessageBoxButtons.OK, MessageBoxIcon.Information)

            MostrarSelectorCombinacionesPilas()

            ' Abrir Info Pilas para que el usuario revise configuración y
            ' lance "OK → calcular" con las demandas nuevas ya cargadas.
            Form_01_00_PagInfoPilas.Show()
            Form_01_00_PagInfoPilas.BringToFront()

        Catch ex As Exception
            Logger.Error(ex, "Form_01_PagPilas.ActualizarDemandas", ofd.FileName)
            MessageBox.Show("Error al actualizar demandas:" & vbCrLf & ex.Message,
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Me.Cursor = Cursors.Arrow
        End Try
    End Sub

    Private Sub MostrarSelectorCombinacionesPilas()
        ' Las cinco familias en una sola tabla, la misma de Pilotes (antes eran
        ' cinco ventanas seguidas).
        Dim pilas = Proyecto.Elementos.Pilas
        Dim pilotes = Proyecto.Elementos.Pilotes
        Dim otra = If(pilotes IsNot Nothing AndAlso pilotes.TieneFamilias(), pilotes.Familias, Nothing)
        Dim r = FamiliasCombinacionesDialog.Pedir(Me, pilas.Lista_Combinaciones, pilas.Familias(), otra, "Pilotes")
        If r Is Nothing Then Return
        pilas.AplicarFamilias(r)
        _hayCambiosPilas = True
    End Sub

    Private Sub ImportarDemandasToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ImportarDemandasToolStripMenuItem.Click

        Dim openFD As New OpenFileDialog()
        With openFD
            .Title = "Seleccionar archivo de resultados ETABS"
            .Filter = "Archivos Excel (*.xls;*.xlsx)|*.xls;*.xlsx|Todos los archivos (*.*)|*.*"
            .Multiselect = False

            If .ShowDialog() = DialogResult.OK Then
                Dim path As String = .FileName
                Me.Cursor = Cursors.WaitCursor

                Try
                    ' Leer cada hoja
                    Proyecto.Elementos.Pilas.Tabla_JointReactions = LeerHojaExcel(path, "Joint Reactions")

                    MsgBox("Importación completada correctamente.", MsgBoxStyle.Information)

                    Proyecto.Elementos.Pilas.Reactions = DataTableToReactions(Proyecto.Elementos.Pilas.Tabla_JointReactions)
                    _hayCambiosPilas = True

                    ' 🔹 Extraer combinaciones únicas
                    Proyecto.Elementos.Pilas.Lista_Combinaciones = Proyecto.Elementos.Pilas.Reactions.Select(Function(r) r.LoadCase) _
                                                        .Where(Function(x) Not String.IsNullOrWhiteSpace(x)) _
                                                        .Distinct() _
                                                        .OrderBy(Function(x) x) _
                                                        .ToList()


                    MostrarSelectorCombinacionesPilas()

                    MsgBox("Importación completada.", MsgBoxStyle.Information)

                Catch ex As Exception
                    MsgBox("Error al importar: " & ex.Message, MsgBoxStyle.Critical)
                Finally
                    Me.Cursor = Cursors.Arrow
                End Try
            End If
        End With





    End Sub

    Private Sub ReporteToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ReporteToolStripMenuItem.Click
        If Not PreflightValidador.HayPilasImportadas(Proyecto) Then Return
        If Not ConfirmarResultadosViejos() Then Return
        Dim frm As New Form_Reporte_Pilas()
        frm.Show()
    End Sub

    Private Sub DiagramaDiametroToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles DiagramaDiametroToolStripMenuItem.Click
        If Not PreflightValidador.HayPilasImportadas(Proyecto) Then Return
        Dim frm As New Form_DiagramaInteraccionPilas_Resumen()
        frm.Show()
    End Sub

    Private Sub GraficasResumenToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles GraficasResumenToolStripMenuItem.Click

        If Proyecto Is Nothing OrElse Proyecto.Elementos.Pilas Is Nothing OrElse
           Proyecto.Elementos.Pilas.ListaElementos Is Nothing OrElse
           Proyecto.Elementos.Pilas.ListaElementos.Count = 0 Then
            MessageBox.Show("Primero importe y calcule los datos de pilas.",
                            "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim frm As New Form_Graficos_Pilas()
        frm.Show(Me)

    End Sub

    Private Sub PlantaPilas_Click(sender As Object, e As EventArgs)

        If Proyecto Is Nothing OrElse Proyecto.Elementos.Pilas Is Nothing OrElse
           Proyecto.Elementos.Pilas.ListaElementos Is Nothing OrElse
           Proyecto.Elementos.Pilas.ListaElementos.Count = 0 Then
            MessageBox.Show("Primero importe y calcule los datos de pilas.",
                            "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim frm As New Form_Planta_Pilas() With {
            .Proyecto = Proyecto,
            .GridLines = Proyecto?.Elementos?.Grids?.GridLines
        }
        frm.Show(Me)

    End Sub

    Private _hayCambiosPilas As Boolean = False
    Private _ultimoGuardadoPilas As DateTime = DateTime.Now
    Private _timerAutoSavePilas As New Timer With {.Interval = 60000}

    Private Sub Form_01_PagPilas_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ' Ajusta la ventana al monitor y habilita scroll vertical: la maqueta
        ' de este formulario tiene Y y altos fijos y no cabe en pantallas bajas.
        PilaVerticalAdaptable.AjustarAPantallaConScroll(Me)
        Dim itemAyuda As New ToolStripMenuItem("? Tablas ETABS")
        itemAyuda.ForeColor = Color.White
        itemAyuda.BackColor = Color.FromArgb(87, 87, 87)
        AddHandler itemAyuda.Click, Sub(s, ev) Form_AyudaImportacion.MostrarModulo("Pilas")
        MenuStrip1.Items.Add(itemAyuda)

        ' Nuevo ítem: Importar ETABS con detección automática Frame + Pier
        Dim sep As New ToolStripSeparator()
        sep.BackColor = Color.FromArgb(87, 87, 87)
        Importar_Pilas.DropDownItems.Add(sep)

        Dim itemETABSFP As New ToolStripMenuItem("Importar ETABS (Frame + Pier)...")
        itemETABSFP.ForeColor = Color.White
        itemETABSFP.BackColor = Color.FromArgb(87, 87, 87)
        itemETABSFP.ToolTipText = "Detecta pilas Frame y Pier desde Joint Reactions y Pier Forces"
        AddHandler itemETABSFP.Click, AddressOf ImportarETABSFramePier_Click
        Importar_Pilas.DropDownItems.Add(itemETABSFP)

        Dim itemElemForces As New ToolStripMenuItem("Importar Frame como Pilas (Element Forces)...")
        itemElemForces.ForeColor = Color.White
        itemElemForces.BackColor = Color.FromArgb(87, 87, 87)
        itemElemForces.ToolTipText = "Lee 'Element Forces - Columns': P, V2, V3, M2, M3 en sección gobernante por combinación"
        AddHandler itemElemForces.Click, AddressOf ImportarFrameElementForces_Click
        Importar_Pilas.DropDownItems.Add(itemElemForces)

        Dim itemInfoPilas As New ToolStripMenuItem("Info Pilas")
        itemInfoPilas.ForeColor = Color.White
        itemInfoPilas.BackColor = Color.FromArgb(87, 87, 87)
        AddHandler itemInfoPilas.Click, Sub(s, ev)
                                            Form_01_00_PagInfoPilas.Show()
                                            Form_01_00_PagInfoPilas.BringToFront()
                                        End Sub
        VerToolStripMenuItem.DropDownItems.Add(itemInfoPilas)

        Dim itemPlantaPilas As New ToolStripMenuItem("Planta de Pilas")
        itemPlantaPilas.ForeColor = Color.White
        itemPlantaPilas.BackColor = Color.FromArgb(87, 87, 87)
        itemPlantaPilas.ToolTipText = "Vista en planta con las pilas escaladas y coloreadas según su C/D"
        AddHandler itemPlantaPilas.Click, AddressOf PlantaPilas_Click
        VerToolStripMenuItem.DropDownItems.Add(itemPlantaPilas)


        ' Igual que Columnas: el Designer deja Ver=False hasta calcular, pero la
        ' planta soporta estado vacío y debe estar siempre accesible.
        VerToolStripMenuItem.Enabled = True

        Dim sepOpc As New ToolStripSeparator() With {.BackColor = Color.FromArgb(87, 87, 87)}
        OpcionesToolStripMenuItem.DropDownItems.Add(sepOpc)
        Dim itemFactorManual As New ToolStripMenuItem("Factor Manual Flexo-Compresión...")
        itemFactorManual.ForeColor = Color.White
        itemFactorManual.BackColor = Color.FromArgb(87, 87, 87)
        AddHandler itemFactorManual.Click, AddressOf FactorManualDI_Click
        OpcionesToolStripMenuItem.DropDownItems.Add(itemFactorManual)

        Dim itemCondiciones As New ToolStripMenuItem("Condiciones del proyecto...")
        itemCondiciones.ForeColor = Color.White
        itemCondiciones.BackColor = Color.FromArgb(87, 87, 87)
        itemCondiciones.ToolTipText = "Refuerzo transversal de las pilas: estribos cerrados o espiral (φ y Pn,máx)"
        AddHandler itemCondiciones.Click, AddressOf CondicionesProyecto_Click
        OpcionesToolStripMenuItem.DropDownItems.Add(itemCondiciones)

        AddHandler _timerAutoSavePilas.Tick, AddressOf AutoSavePilas_Tick
        _timerAutoSavePilas.Start()
        RefrescarDesdeProyecto()
    End Sub

    ''' <summary>
    ''' Opciones → Condiciones del proyecto. Si cambia espiral / estribos
    ''' cerrados, recalcula el DI y la flexo-compresión de las pilas que ya
    ''' tienen refuerzo, y refresca las tablas.
    ''' </summary>
    Private Sub CondicionesProyecto_Click(sender As Object, e As EventArgs)
        Dim pilas = Proyecto.Elementos.Pilas
        Using frm As New Form_01_CondicionesProyecto(pilas)
            If frm.ShowDialog(Me) <> DialogResult.OK OrElse Not frm.Cambio Then Return
        End Using
        _hayCambiosPilas = True
        Dim n As Integer = 0
        Try
            Me.Cursor = Cursors.WaitCursor
            For Each p In pilas.ListaElementos
                If String.IsNullOrEmpty(p.N_Barra_Long) OrElse p.Cant_Barras_Long <= 0 Then Continue For
                If PilaService.CalcularDIyFlexo(p, pilas) Then n += 1
            Next
            RefrescarDesdeProyecto()
        Catch ex As Exception
            Logger.Error(ex, "Form_01_PagPilas.CondicionesProyecto_Click")
        Finally
            Me.Cursor = Cursors.Default
        End Try
        Logger.Info("Form_01_PagPilas.CondicionesProyecto",
                    $"Transversal = {pilas.Transversal_Circular}; {n} pilas recalculadas")
        If n > 0 Then
            MessageBox.Show($"Refuerzo transversal: {If(pilas.EsEspiral, "espiral", "estribos cerrados")}." & vbCrLf &
                            $"Se recalcularon el diagrama de interacción y la flexo-compresión de {n} pilas.",
                            "Condiciones del proyecto", MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If
    End Sub

    Private Sub FactorManualDI_Click(sender As Object, e As EventArgs)
        If Proyecto.Elementos.Pilas.ListaElementos Is Nothing OrElse Proyecto.Elementos.Pilas.ListaElementos.Count = 0 Then
            MessageBox.Show("No hay pilas calculadas. Ejecute el análisis primero.", "Factor Manual", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim frm As New Form_01_FactorManualPilas()
        If frm.ShowDialog() = DialogResult.OK Then
            ActualizarFactoresInteraccionTabla()
        End If
    End Sub

    Public Sub ActualizarFactoresInteraccionTabla()
        Dim pilas = Proyecto.Elementos.Pilas.ListaElementos
        Dim colorOKB As Color = Color.FromArgb(198, 239, 206)
        Dim colorOKT As Color = Color.FromArgb(0, 97, 0)
        Dim colorMalB As Color = Color.FromArgb(255, 199, 206)
        Dim colorMalT As Color = Color.FromArgb(156, 0, 6)

        For i = 0 To pilas.Count - 1
            Dim p = pilas(i)
            Dim fEfecDiag As Single = p.F_Diagonal_Efectivo
            Dim fEfecCortes As Single = p.F_CortesH_Efectivo
            Dim mandoManDiag As Boolean = (p.Factor_Manual_DI > p.Factor_Diagonal)
            Dim mandoManCort As Boolean = (p.Factor_Manual_DI > p.Factor_CortesH)

            If TablaRevi.Rows.Count > i Then
                TablaRevi.Rows(i).Cells(21).Value = Math.Round(fEfecCortes, 2)
                TablaRevi.Rows(i).Cells(22).Value = Math.Round(fEfecDiag, 2)
                Dim manCell = {(21, mandoManCort), (22, mandoManDiag)}
                For Each pareja In manCell
                    Dim ci = pareja.Item1
                    Dim v = CDbl(TablaRevi.Rows(i).Cells(ci).Value)
                    TablaRevi.Rows(i).Cells(ci).Style.BackColor = If(v >= 0.9, colorOKB, colorMalB)
                    TablaRevi.Rows(i).Cells(ci).Style.ForeColor = If(v >= 0.9, colorOKT, colorMalT)
                    TablaRevi.Rows(i).Cells(ci).Style.Font = If(pareja.Item2, New Font(TablaRevi.Font, FontStyle.Bold Or FontStyle.Italic), Nothing)
                Next
            End If

            If Tabla_ResumenVisual.Rows.Count > i Then
                Dim okInterac = fEfecDiag >= 0.9 AndAlso fEfecCortes >= 0.9
                Tabla_ResumenVisual.Rows(i).Cells(4).Value = If(okInterac, "Ok", "Revisar")
                Tabla_ResumenVisual.Rows(i).Cells(4).Style.BackColor = If(okInterac, colorOKB, colorMalB)
                Tabla_ResumenVisual.Rows(i).Cells(4).Style.ForeColor = If(okInterac, colorOKT, colorMalT)
            End If
        Next
    End Sub

    Private Sub AutoSavePilas_Tick(sender As Object, e As EventArgs)
        If Not _hayCambiosPilas Then Exit Sub
        If String.IsNullOrEmpty(Proyecto.Ruta) Then Exit Sub
        If (DateTime.Now - _ultimoGuardadoPilas).TotalMinutes < 10 Then Exit Sub
        Try
            Funciones_Programa.Serializar(Proyecto.Ruta, Proyecto)
            _ultimoGuardadoPilas = DateTime.Now
            _hayCambiosPilas = False
        Catch
        End Try
    End Sub

    ' ── Resultados de una versión anterior del cálculo ────────────
    Private _itemAvisoVersion As ToolStripMenuItem
    Private _pilasAvisadas As cPilas

    ''' <summary>Muestra u oculta el aviso fijo de la barra de menú.</summary>
    Public Sub ActualizarAvisoVersion()
        Dim viejo = Proyecto?.Elementos?.Pilas IsNot Nothing AndAlso Proyecto.Elementos.Pilas.ResultadosDesactualizados()
        If _itemAvisoVersion Is Nothing Then
            If Not viejo Then Return
            _itemAvisoVersion = New ToolStripMenuItem("⚠ Resultados de una versión anterior: recalcular") With {
                .ForeColor = Color.Black, .BackColor = Color.FromArgb(242, 200, 100),
                .ToolTipText = "Clic: abrir Info Pilas. Al presionar OK se recalcula."}
            AddHandler _itemAvisoVersion.Click, Sub(s, ev)
                                                    Form_01_00_PagInfoPilas.Show()
                                                    Form_01_00_PagInfoPilas.WindowState = FormWindowState.Normal
                                                    Form_01_00_PagInfoPilas.BringToFront()
                                                End Sub
            MenuStrip1.Items.Add(_itemAvisoVersion)
        End If
        _itemAvisoVersion.Visible = viejo
    End Sub

    ''' <summary>
    ''' Aviso al abrir: una vez por proyecto y solo con el módulo a la vista (la
    ''' página principal refresca todos los módulos aunque estén ocultos).
    ''' </summary>
    Private Sub AvisarVersionCalculo()
        ActualizarAvisoVersion()
        Dim pilas = Proyecto?.Elementos?.Pilas
        If Not Visible OrElse Not IsHandleCreated OrElse pilas Is Nothing OrElse pilas Is _pilasAvisadas Then Return
        If Not pilas.ResultadosDesactualizados() Then Return
        _pilasAvisadas = pilas
        BeginInvoke(New Action(
            Sub() MessageBox.Show(Me,
                "Los resultados de pilas de este proyecto se calcularon con una versión anterior de ARCO." & vbCrLf & vbCrLf &
                "Cambió el cálculo de la flexo-compresión, del cortante y de las pilas huecas, así que una pila que " &
                "cumplía puede dejar de cumplir." & vbCrLf & vbCrLf &
                "Para actualizarlos: Ver → Info Pilas → OK. ARCO no recalcula por su cuenta.",
                "Resultados de una versión anterior", MessageBoxButtons.OK, MessageBoxIcon.Warning)))
    End Sub

    Private Sub Form_01_PagPilas_VisibleChanged(sender As Object, e As EventArgs) Handles MyBase.VisibleChanged
        AvisarVersionCalculo()
    End Sub

    ''' <summary>Antes de sacar un documento con resultados viejos. True = seguir.</summary>
    Private Function ConfirmarResultadosViejos() As Boolean
        If Not Proyecto.Elementos.Pilas.ResultadosDesactualizados() Then Return True
        Return MessageBox.Show("Estos resultados son de una versión anterior del cálculo y no se han actualizado." & vbCrLf & vbCrLf &
                               "¿Generar el reporte de todas formas?", "Resultados de una versión anterior",
                               MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) = DialogResult.Yes
    End Function

    ''' <summary>
    ''' Llamado por la página principal al abrir un proyecto.
    ''' Sigue el mismo flujo que Open() pero sin deserializar ni sincronizar.
    ''' </summary>
    Public Sub RefrescarDesdeProyecto()
        Proyecto = Form_00_PaginaPrincipal.proyecto
        AvisarVersionCalculo()
        If Proyecto.Elementos.Pilas.ListaElementos.Count = 0 Then Return
        BorrarDatos()
        Rellenar()
        Tabla_ResumenVisual.Visible = True
        Label20.Visible = True
        ResumenDI.Visible = True
        VerToolStripMenuItem.Enabled = True
        ExportarToolStripMenuItem.Enabled = True
    End Sub

    Private Sub VerToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles VerToolStripMenuItem.Click
        ' Abre el dropdown — la acción real está en el subitem "Info Pilas"
    End Sub

    Private Sub Form_01_PagPilas_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
        If Not _hayCambiosPilas Then Exit Sub
Dim r = MessageBox.Show("Hay cambios sin guardar. ¿Guardar antes de cerrar?",
                                "Cerrar", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning)
        If r = DialogResult.Yes Then GuardarToolStripMenuItem_Click(sender, e)
        If r = DialogResult.Cancel Then e.Cancel = True
    End Sub

    ' ─── Importación desde Element Forces - Columns (fuerzas de elemento, sección gobernante) ───
    Private Sub ImportarFrameElementForces_Click(sender As Object, e As EventArgs)
        Dim ofd As New OpenFileDialog()
        ofd.Title = "Seleccionar archivo ETABS — Element Forces Columns"
        ofd.Filter = "Archivos Excel (*.xls;*.xlsx)|*.xls;*.xlsx|Todos los archivos (*.*)|*.*"
        ofd.Multiselect = False
        If ofd.ShowDialog() <> DialogResult.OK Then Return

        Me.Cursor = Cursors.WaitCursor
        Dim candidatos As List(Of cCandidatoPila)
        Dim backdrop As GeometriaEstructural = Nothing
        Try
            candidatos = DetectarPilasDesdeElementForces(ofd.FileName, backdrop)
        Catch ex As Exception
            Logger.Error(ex, "Form_01_PagPilas.ImportarFrameElementForces_Click", "Error durante detección")
            MessageBox.Show("Error al procesar el archivo ETABS:" & vbCrLf & ex.Message,
                            "Error de lectura", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        Finally
            Me.Cursor = Cursors.Arrow
        End Try

        If candidatos Is Nothing OrElse candidatos.Count = 0 Then
            MessageBox.Show(
                "No se encontraron columnas Frame en 'Element Forces - Columns'." & vbCrLf & vbCrLf &
                "Verifique que el Excel de ETABS contenga las hojas:" & vbCrLf &
                "  - 'Element Forces - Columns'  (E23)  o  'Column Forces'  (E17)" & vbCrLf &
                "  - 'Objects and Elements - Joints'  (para ubicación en planta)" & vbCrLf &
                "  - 'Objects and Elements - Frames'  (para geometría estructural)",
                "Sin elementos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim desc As String =
            "Fuerzas de elemento Frame leídas desde 'Element Forces - Columns'.  " &
            "Sección gobernante: mayor momento resultante √(M²₂ + M²₃) por combinación."

        Dim frmValidar As New Form_01_ImportarETABS(
            candidatos,
            If(backdrop IsNot Nothing, backdrop.JointsXY, Nothing),
            If(backdrop IsNot Nothing, backdrop.FramesXY, Nothing),
            desc)
        frmValidar.ShowDialog()

        If Not frmValidar.ImportacionConfirmada Then Return

        _hayCambiosPilas = True
        MostrarSelectorCombinacionesPilas()

        Dim nSel As Integer = Proyecto.Elementos.Pilas.Reactions _
            .Select(Function(r) r.JointLabel).Distinct().Count()
        MessageBox.Show(
            "Importación completada exitosamente:" & vbCrLf &
            "  - Elementos Frame importados: " & nSel & vbCrLf &
            "  - Combinaciones disponibles:  " & Proyecto.Elementos.Pilas.Lista_Combinaciones.Count,
            "Importación completada", MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

    ' ─── Importación automática ETABS E23: detecta Frame y Pier en un solo paso ───
    Private Sub ImportarETABSFramePier_Click(sender As Object, e As EventArgs)
        Dim ofd As New OpenFileDialog()
        ofd.Title = "Seleccionar archivo ETABS E23 (Joint Reactions + Pier Forces)"
        ofd.Filter = "Archivos Excel (*.xls;*.xlsx)|*.xls;*.xlsx|Todos los archivos (*.*)|*.*"
        ofd.Multiselect = False

        If ofd.ShowDialog() <> DialogResult.OK Then Return

        Dim rutaArchivo As String = ofd.FileName
        Me.Cursor = Cursors.WaitCursor

        Dim candidatos As List(Of cCandidatoPila)
        Try
            candidatos = DetectarCandidatosETABS(rutaArchivo)
        Catch ex As Exception
            Logger.Error(ex, "Form_01_PagPilas.ImportarETABSFramePier_Click", "Error durante detección de candidatos")
            MessageBox.Show("Error al procesar el archivo ETABS:" & vbCrLf & ex.Message,
                            "Error de lectura", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        Finally
            Me.Cursor = Cursors.Arrow
        End Try

        If candidatos.Count = 0 Then
            MessageBox.Show("No se detectaron apoyos en el archivo." & vbCrLf &
                            "Verifique que contenga las hojas:" & vbCrLf &
                            "  - 'Joint Reactions'" & vbCrLf &
                            "  - 'Objects and Elements - Joints'" & vbCrLf &
                            "  - 'Objects and Elements - Frames'" & vbCrLf &
                            "  - 'Pier Forces'",
                            "Sin candidatos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim frmValidar As New Form_01_ImportarETABS(candidatos)
        frmValidar.ShowDialog()

        If Not frmValidar.ImportacionConfirmada Then Return

        _hayCambiosPilas = True

        MostrarSelectorCombinacionesPilas()

        Dim nFrames As Integer = Proyecto.Elementos.Pilas.Reactions _
            .Where(Function(r) r.SourceType = "Frame") _
            .Select(Function(r) r.JointLabel) _
            .Distinct().Count()
        Dim nPiers As Integer = Proyecto.Elementos.Pilas.Reactions _
            .Where(Function(r) r.SourceType = "Pier") _
            .Select(Function(r) r.JointLabel) _
            .Distinct().Count()
        Dim nCombos As Integer = Proyecto.Elementos.Pilas.Lista_Combinaciones.Count

        MessageBox.Show("Importacion completada exitosamente:" & vbCrLf &
                        "  - Pilas tipo Frame: " & nFrames & vbCrLf &
                        "  - Pilas tipo Pier:  " & nPiers & vbCrLf &
                        "  - Total apoyos: " & (nFrames + nPiers) & vbCrLf &
                        "  - Combinaciones disponibles: " & nCombos,
                        "Importacion ETABS completada",
                        MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

End Class