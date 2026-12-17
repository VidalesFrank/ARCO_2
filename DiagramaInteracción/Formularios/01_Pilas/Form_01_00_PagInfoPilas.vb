Imports ARCO.Funciones_00_Varias
Imports ARCO.PilaService
Public Class Form_01_00_PagInfoPilas
    Public Shared Proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto

    Private Sub Form_01_00_PagInfoPilas_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        PoblarTablaElementos()
    End Sub

    ''' <summary>Rellena Tabla_Elementos desde ListaElementos. Se llama al cargar el form (también en reaperturas tras cierre).</summary>
    Public Sub PoblarTablaElementos()
        Dim lista = Form_00_PaginaPrincipal.proyecto.Elementos.Pilas.ListaElementos
        If lista.Count = 0 Then Return
        Tabla_Elementos.Rows.Clear()
        For i = 0 To lista.Count - 1
            Dim p As Elemento_Pila = lista(i)
            Tabla_Elementos.Rows.Add()
            Tabla_Elementos.Rows(i).Cells(0).Value = p.Name_Label
            Tabla_Elementos.Rows(i).Cells(1).Value = p.Name_Elemento
            Tabla_Elementos.Rows(i).Cells(2).Value = p.Df
            Tabla_Elementos.Rows(i).Cells(3).Value = p.Dc
            Tabla_Elementos.Rows(i).Cells(4).Value = p.L_Pila
            Tabla_Elementos.Rows(i).Cells(5).Value = p.Opcion_Hueca
            Tabla_Elementos.Rows(i).Cells(6).Value = p.Esp_Anillo
            Tabla_Elementos.Rows(i).Cells(7).Value = p.N_Barra_Long
            Tabla_Elementos.Rows(i).Cells(8).Value = p.Acero_Long
            Tabla_Elementos.Rows(i).Cells(9).Value = p.Cant_Barras_Long
            Tabla_Elementos.Rows(i).Cells(10).Value = p.fc
        Next
    End Sub

    Private Sub Button1_Click(sender As Object, e As EventArgs) Handles Button1.Click

        Proyecto = Form_01_PagPilas.Proyecto

        ' Antes de borrar nada: una pila hueca sin espesor válido no se puede calcular.
        Dim malas = Tabla_Elementos.Rows.Cast(Of DataGridViewRow)().Where(
            Function(f)
                If f.IsNewRow OrElse CStr(f.Cells(5).Value) <> "Si" Then Return False
                Dim d, t As Single
                Single.TryParse(CStr(f.Cells(2).Value), d)
                Single.TryParse(CStr(f.Cells(6).Value), t)
                Return Not PilaService.EspesorAnilloValido(d, "Si", t)
            End Function).Select(Function(f) CStr(f.Cells(1).Value)).ToList()
        If malas.Count > 0 Then
            MessageBox.Show("Estas pilas están marcadas como huecas pero el espesor del anillo no es válido " &
                            "(debe ser mayor que 0 y menor que la mitad del diámetro): " & String.Join(", ", malas),
                            "Espesor del anillo", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Form_01_PagPilas.ComboElementos.Items.Clear()

        Try

        Dim valorCaja = Function(t As String) If(String.IsNullOrWhiteSpace(t), 0.0F, CSng(t))
        Proyecto.Elementos.Pilas.Esf_Adm_Est = valorCaja(Form_01_PagPilas.EadmEst.Text)
        Proyecto.Elementos.Pilas.Esf_Adm_Din = valorCaja(Form_01_PagPilas.EadmDin.Text)
        Proyecto.Elementos.Pilas.Esf_Frccion = valorCaja(Form_01_PagPilas.Esf_Friccion.Text)
        Dim familias = Proyecto.Elementos.Pilas.Familias()
        Dim par = ParametrosCalculoPila.De(Proyecto.Elementos.Pilas)

        For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Count - 1

            Dim Label_Element As String : Label_Element = Tabla_Elementos.Rows(i).Cells(0).Value
            Dim Elemento = Proyecto.Elementos.Pilas.ListaElementos.Find(Function(p) p.Name_Label = Label_Element)

            Elemento.Name_Elemento = Tabla_Elementos.Rows(i).Cells(1).Value
            Elemento.Df = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(2).Value, 0))
            Elemento.Dc = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(3).Value, 0))
            Elemento.L_Pila = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(4).Value, 0))
            Elemento.Opcion_Hueca = Tabla_Elementos.Rows(i).Cells(5).Value
            Elemento.Esp_Anillo = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(6).Value, 0))
            Elemento.N_Barra_Long = Tabla_Elementos.Rows(i).Cells(7).Value
            Elemento.Acero_Long = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(8).Value, 0))
            Elemento.Cant_Barras_Long = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(9).Value, 0))
            Elemento.fc = Convert.ToSingle(If(Tabla_Elementos.Rows(i).Cells(10).Value, 0))

            Elemento.N_Barra_Trans = Form_01_PagPilas.RefuerzoTransv.Text
            Elemento.Separacion_Trans = Convert.ToSingle(Form_01_PagPilas.Separacion.Text)

            PilaService.CalcularPila(Elemento, Proyecto.Elementos.Pilas.Reactions, familias, par)
            Form_01_PagPilas.Tabla_ResumenVisual.Rows.Add()
            Form_01_PagPilas.TablaRevi.Rows.Add()
        Next

        For i = 0 To Proyecto.Elementos.Pilas.ListaElementos.Count - 1
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(0).Value = Proyecto.Elementos.Pilas.ListaElementos(i).Name_Elemento
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(1).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Ps_Estatica, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(2).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Ps_Dinamica, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(3).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Pu_Estatica, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(4).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Pu_Dinamica, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(5).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).P_Traccion, 2)
            ' Los cinco chequeos van con AsignarCD: un C/D en 0 no se pinta de rojo, se
            ' escribe "—". Rojo significaría "no cumple", y lo que pasa es que no aplica
            ' (sin combinaciones de esa familia, o sin tracción en el Chequeo 5).
            Dim pila As Elemento_Pila = Proyecto.Elementos.Pilas.ListaElementos(i)
            ReporteGridHelpers.AsignarCD(Form_01_PagPilas.TablaRevi.Rows(i).Cells(6), pila.Check1_PsE, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(Form_01_PagPilas.TablaRevi.Rows(i).Cells(7), pila.Check2_PsD, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(Form_01_PagPilas.TablaRevi.Rows(i).Cells(8), pila.Check3_PuE, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(Form_01_PagPilas.TablaRevi.Rows(i).Cells(9), pila.Check4_PuD, guionSinDato:=True)
            ReporteGridHelpers.AsignarCD(Form_01_PagPilas.TablaRevi.Rows(i).Cells(10), pila.Check5_PuT, guionSinDato:=True)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(11).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).EsfE_Trans, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(12).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).EsfD_Trans, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(13).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Relacion_EsfE, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(14).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Relacion_EsfD, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(15).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Vn, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(16).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Vu, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(17).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).FactorShear, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(18).Value = Proyecto.Elementos.Pilas.ListaElementos(i).Check_V2
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(19).Value = Proyecto.Elementos.Pilas.ListaElementos(i).Check_V3
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(20).Value = Proyecto.Elementos.Pilas.ListaElementos(i).Cuantia
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(21).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).F_CortesH_Efectivo, 2)
            Form_01_PagPilas.TablaRevi.Rows(i).Cells(22).Value = Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).F_Diagonal_Efectivo, 2)

            Form_01_PagPilas.ComboElementos.Items.Add(Proyecto.Elementos.Pilas.ListaElementos(i).Name_Elemento)

            ' Desde 11: los chequeos 1..5 (6..10) ya quedaron pintados por AsignarCD.
            For j = 11 To 22
                If j <> 11 And j <> 12 And j <> 15 And j <> 16 And j <> 18 And j <> 19 And j <> 20 Then
                    If Form_01_PagPilas.TablaRevi.Rows(i).Cells(j).Value >= UMBRAL_CD Then
                        Form_01_PagPilas.TablaRevi.Rows(i).Cells(j).Style.BackColor = Color.FromArgb(198, 239, 206)
                        Form_01_PagPilas.TablaRevi.Rows(i).Cells(j).Style.ForeColor = Color.FromArgb(0, 97, 0)
                    Else
                        Form_01_PagPilas.TablaRevi.Rows(i).Cells(j).Style.BackColor = Color.FromArgb(255, 199, 206)
                        Form_01_PagPilas.TablaRevi.Rows(i).Cells(j).Style.ForeColor = Color.FromArgb(156, 0, 6)
                    End If
                End If
            Next

            Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(0).Value = Proyecto.Elementos.Pilas.ListaElementos(i).Name_Elemento
            ' Los cinco chequeos, no solo los cuatro de compresión: una pila que se
            ' levanta y no tiene acero para el tirón no puede decir "Ok".
            If CumpleEsfuerzos(Proyecto.Elementos.Pilas.ListaElementos(i)) Then
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(1).Value = "Ok"
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(1).Style.BackColor = Color.FromArgb(198, 239, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(1).Style.ForeColor = Color.FromArgb(0, 97, 0)
            Else
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(1).Style.BackColor = Color.FromArgb(255, 199, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(1).Style.ForeColor = Color.FromArgb(156, 0, 6)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(1).Value = "Revisar"
            End If
            If Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Relacion_EsfD, 2) >= 0.9 And Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).Relacion_EsfE, 2) >= 0.9 Then
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(2).Value = "Ok"
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(2).Style.BackColor = Color.FromArgb(198, 239, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(2).Style.ForeColor = Color.FromArgb(0, 97, 0)
            Else
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(2).Style.BackColor = Color.FromArgb(255, 199, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(2).Style.ForeColor = Color.FromArgb(156, 0, 6)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(2).Value = "Revisar"
            End If
            If Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).FactorShear, 2) >= 0.9 Then
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(3).Value = "Ok"
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(3).Style.BackColor = Color.FromArgb(198, 239, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(3).Style.ForeColor = Color.FromArgb(0, 97, 0)
            Else
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(3).Style.BackColor = Color.FromArgb(255, 199, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(3).Style.ForeColor = Color.FromArgb(156, 0, 6)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(3).Value = "Revisar"
            End If
            If Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).F_CortesH_Efectivo, 2) >= 0.9 And Math.Round(Proyecto.Elementos.Pilas.ListaElementos(i).F_Diagonal_Efectivo, 2) >= 0.9 Then
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(4).Value = "Ok"
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(4).Style.BackColor = Color.FromArgb(198, 239, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(4).Style.ForeColor = Color.FromArgb(0, 97, 0)
            Else
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(4).Value = "Revisar"
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(4).Style.BackColor = Color.FromArgb(255, 199, 206)
                Form_01_PagPilas.Tabla_ResumenVisual.Rows(i).Cells(4).Style.ForeColor = Color.FromArgb(156, 0, 6)
            End If
        Next

        Form_01_PagPilas.ComboElementos.Text = Proyecto.Elementos.Pilas.ListaElementos(0).Name_Elemento
        Me.WindowState = FormWindowState.Minimized
        Form_01_PagPilas.Tabla_ResumenVisual.Visible = True
        Form_01_PagPilas.Label20.Visible = True

        Form_01_PagPilas.ExportarToolStripMenuItem.Enabled = True
        Form_01_PagPilas.VerToolStripMenuItem.Enabled = True
        Proyecto.Elementos.Pilas.VersionCalculo = PilaService.VERSION_CALCULO
        Form_01_PagPilas.ActualizarAvisoVersion()
        MessageBox.Show("Análisis Finalizado con Éxito.", "Ejecución de Análisis", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As FormatException
            Logger.Warning("Form_01_00_PagInfoPilas.Button1_Click", "Dato de entrada inválido: " & ex.Message)
            MessageBox.Show("Verifique que todos los campos numéricos de la tabla tengan valores válidos.", "Dato inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Catch ex As Exception
            Logger.Error(ex, "Form_01_00_PagInfoPilas.Button1_Click", "Error durante el análisis de pilas")
            MessageBox.Show("Error durante el análisis. Revise el log para más detalles.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub Op_Seccion_SelectedIndexChanged(sender As Object, e As DataGridViewCellEventArgs) Handles Tabla_Elementos.CellValueChanged
        If e.ColumnIndex = 7 AndAlso e.RowIndex >= 0 Then
            Dim cellVal As Object = Tabla_Elementos.Rows(e.RowIndex).Cells(7).Value
            Dim barVal As String = If(cellVal IsNot Nothing, cellVal.ToString().Trim(), "")
            If barVal <> "Usuario" AndAlso Not String.IsNullOrEmpty(barVal) Then
                Tabla_Elementos.Rows(e.RowIndex).Cells(8).Value = AreaRefuerzo(barVal)
            End If
        End If
    End Sub

    Private Sub Tabla_Elementos_KeyDown(sender As Object, e As KeyEventArgs) Handles Tabla_Elementos.KeyDown
        If e.Control AndAlso e.KeyCode = Keys.V Then
            Dim clipText As String = Clipboard.GetText()
            If String.IsNullOrEmpty(clipText) Then Return

            Dim rows() As String = clipText.TrimEnd(CChar(vbCr), CChar(vbLf)).Split(CChar(vbLf))
            Dim startRow As Integer = If(Tabla_Elementos.CurrentCell IsNot Nothing, Tabla_Elementos.CurrentCell.RowIndex, 0)
            Dim startCol As Integer = If(Tabla_Elementos.CurrentCell IsNot Nothing, Tabla_Elementos.CurrentCell.ColumnIndex, 0)

            For r As Integer = 0 To rows.Length - 1
                Dim targetRow As Integer = startRow + r
                If targetRow >= Tabla_Elementos.Rows.Count Then Exit For
                Dim cells() As String = rows(r).TrimEnd(CChar(vbCr)).Split(CChar(vbTab))
                For c As Integer = 0 To cells.Length - 1
                    Dim targetCol As Integer = startCol + c
                    If targetCol >= Tabla_Elementos.Columns.Count Then Exit For
                    If Tabla_Elementos.Columns(targetCol).ReadOnly Then Continue For
                    Tabla_Elementos.Rows(targetRow).Cells(targetCol).Value = cells(c)
                Next
            Next
            e.Handled = True
        End If
    End Sub

    Private Sub Form_02_PagInfoPilas_Resize(sender As Object, e As EventArgs) Handles MyBase.Resize
        Button1.Left = (Panel1.Width - Button1.Width) / 2
        Label1.Left = (Panel1.Width - Label1.Width) / 2
    End Sub

    Private Sub Tabla_Elementos_CellContentClick(sender As Object, e As DataGridViewCellEventArgs) Handles Tabla_Elementos.CellContentClick

    End Sub

    Private Sub Tabla_Elementos_DataError(sender As Object, e As DataGridViewDataErrorEventArgs) Handles Tabla_Elementos.DataError
        ' Silenciar errores de asignación en columnas ComboBox (p.ej. valor vacío al abrir proyecto)
        e.Cancel = True
    End Sub
End Class