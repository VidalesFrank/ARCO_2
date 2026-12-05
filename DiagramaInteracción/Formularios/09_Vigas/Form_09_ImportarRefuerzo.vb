Imports System.IO
Imports ARCO.eNumeradores

''' <summary>
''' Vista previa del importador de refuerzo para vigas (arco-refuerzo/1.0).
''' Se abre desde el menú Opciones de Form_09_Vigas cuando el ingeniero elige
''' "Cargar refuerzo (JSON)…".
'''
''' Flujo: el handler del menú llama <see cref="Mostrar"/>, que abre un
''' OpenFileDialog, lee + empareja el JSON, construye esta ventana modal con
''' la grilla de vigas y los filtros. Si el ingeniero confirma, se aplica el
''' refuerzo en memoria y el handler del menú recarga las grillas del módulo.
''' </summary>
Public Class Form_09_ImportarRefuerzo
    Inherits Form

    Private ReadOnly _proyecto As Proyecto
    Private ReadOnly _resultado As RefuerzoImportResultado
    Private ReadOnly _rutaJson As String

    Private _grid As DataGridView
    Private _lblResumen As Label
    Private _chkPorCoord As CheckBox, _chkParcial As CheckBox, _chkBaja As CheckBox
    Private _rdoSoloVacios As RadioButton, _rdoSobrescribir As RadioButton
    Private _chkRespetarRefMod As CheckBox

    ''' <summary>Opciones elegidas por el usuario (solo lectura tras cerrar con OK).</summary>
    Public ReadOnly Property Opciones As RefuerzoImportOpciones
    ''' <summary>Resultado tras aplicar (Nothing si canceló).</summary>
    Public Property Estadisticas As RefuerzoImportEstadisticas

    ' =========================================================================
    ''' <summary>Entry point desde el menú del módulo de Vigas. Abre file dialog,
    ''' lee + empareja y muestra la vista previa. Devuelve True si el ingeniero
    ''' aplicó la importación (el caller debe refrescar sus grillas).</summary>
    Public Shared Function Mostrar(proyecto As Proyecto, owner As IWin32Window) As Boolean
        If proyecto?.Elementos?.Vigas?.Vigas Is Nothing OrElse proyecto.Elementos.Vigas.Vigas.Count = 0 Then
            MessageBox.Show("Importe primero las tablas de ETABS (Importar demandas) del mismo modelo.",
                            "Cargar refuerzo", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return False
        End If

        Using dlg As New OpenFileDialog() With {
            .Title = "Cargar refuerzo (JSON)",
            .Filter = "JSON de refuerzo (*.nsr10.arco.json;*_Refuerzo_ARCO.json;*.json)|*.nsr10.arco.json;*_Refuerzo_ARCO.json;*.json",
            .CheckFileExists = True
        }
            If dlg.ShowDialog(owner) <> DialogResult.OK Then Return False

            Dim dto As RefuerzoImportRootDTO
            Try
                dto = RefuerzoImportService.Leer(dlg.FileName)
            Catch ex As Exception
                Logger.Error(ex, "Form_09_ImportarRefuerzo.Mostrar", dlg.FileName)
                MessageBox.Show("No se pudo leer el archivo:" & Environment.NewLine & ex.Message,
                                "Importación cancelada", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return False
            End Try

            Dim res = RefuerzoImportService.Emparejar(dto, proyecto)
            Using frm As New Form_09_ImportarRefuerzo(proyecto, res, dlg.FileName)
                If frm.ShowDialog(owner) <> DialogResult.OK Then Return False
                Logger.Info("Form_09_ImportarRefuerzo",
                            $"Fuente: {dlg.FileName} · vigas aplicadas={frm.Estadisticas?.VigasAplicadas}")
                Return True
            End Using
        End Using
    End Function

    Public Sub New(proyecto As Proyecto, resultado As RefuerzoImportResultado, rutaJson As String)
        _proyecto = proyecto
        _resultado = resultado
        _rutaJson = rutaJson
        Me.Opciones = New RefuerzoImportOpciones()
        BuildUI()
        RefrescarResumen()
        RefrescarGrilla()
    End Sub

    Public Sub New()
        ' Constructor sin parámetros para el Designer / smoke test. No usar en runtime.
        _proyecto = New Proyecto()
        _resultado = New RefuerzoImportResultado()
        _rutaJson = ""
        Me.Opciones = New RefuerzoImportOpciones()
        BuildUI()
    End Sub

    ' =========================================================================
    Private Sub BuildUI()
        Me.Text = "Cargar refuerzo de vigas (JSON) — vista previa"
        Me.Size = New Size(1000, 640)
        Me.MinimumSize = New Size(820, 500)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.Sizable
        Me.Font = New Font("Segoe UI", 9)

        Dim top As New Panel With {.Dock = DockStyle.Top, .Height = 90, .BackColor = Color.FromArgb(245, 245, 248),
                                    .Padding = New Padding(12, 10, 12, 4)}
        _lblResumen = New Label With {.Dock = DockStyle.Fill, .TextAlign = ContentAlignment.TopLeft,
                                       .Font = New Font("Segoe UI", 9)}
        top.Controls.Add(_lblResumen)

        Dim filtros As New Panel With {.Dock = DockStyle.Top, .Height = 46, .Padding = New Padding(12, 8, 12, 8)}
        _chkPorCoord = New CheckBox With {.Text = "Incluir ""por_coordenadas""", .AutoSize = True, .Location = New Point(0, 6)}
        _chkParcial = New CheckBox With {.Text = "Incluir ""parcial""", .AutoSize = True, .Location = New Point(220, 6)}
        _chkBaja = New CheckBox With {.Text = "Incluir confianza ""baja""", .AutoSize = True, .Location = New Point(380, 6)}
        AddHandler _chkPorCoord.CheckedChanged, Sub(s, e) RefrescarGrilla()
        AddHandler _chkParcial.CheckedChanged, Sub(s, e) RefrescarGrilla()
        AddHandler _chkBaja.CheckedChanged, Sub(s, e) RefrescarGrilla()
        filtros.Controls.AddRange({_chkPorCoord, _chkParcial, _chkBaja})

        _grid = New DataGridView With {.Dock = DockStyle.Fill, .ReadOnly = True,
                                        .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                                        .AllowUserToAddRows = False, .AllowUserToDeleteRows = False,
                                        .RowHeadersVisible = False, .BackgroundColor = Color.White,
                                        .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill}
        _grid.Columns.Add("Story", "Piso")
        _grid.Columns.Add("Label", "Label")
        _grid.Columns.Add("Match", "Match")
        _grid.Columns.Add("Conf", "Confianza")
        _grid.Columns.Add("Accion", "Acción")
        _grid.Columns.Add("Motivo", "Motivo / Notas")
        _grid.Columns("Story").FillWeight = 160
        _grid.Columns("Motivo").FillWeight = 260

        Dim modo As New Panel With {.Dock = DockStyle.Bottom, .Height = 46, .Padding = New Padding(12, 8, 12, 4)}
        _rdoSoloVacios = New RadioButton With {.Text = "Solo llenar vacíos", .Checked = True, .AutoSize = True, .Location = New Point(0, 6)}
        _rdoSobrescribir = New RadioButton With {.Text = "Sobrescribir celdas con valor", .AutoSize = True, .Location = New Point(180, 6)}
        _chkRespetarRefMod = New CheckBox With {.Text = "Sobrescribir incluso lo editado manualmente",
                                                 .AutoSize = True, .Location = New Point(410, 6)}
        modo.Controls.AddRange({_rdoSoloVacios, _rdoSobrescribir, _chkRespetarRefMod})

        Dim botones As New Panel With {.Dock = DockStyle.Bottom, .Height = 52, .BackColor = Color.FromArgb(240, 240, 244)}
        Dim btnExportar As New Button With {.Text = "Exportar informe…", .Size = New Size(140, 32),
                                             .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand,
                                             .Location = New Point(12, 10)}
        AddHandler btnExportar.Click, AddressOf Exportar_Click
        Dim btnAplicar As New Button With {.Text = "  Aplicar", .Size = New Size(110, 32),
                                            .Font = New Font("Segoe UI Semibold", 9, FontStyle.Bold),
                                            .ForeColor = Color.White, .BackColor = Color.FromArgb(87, 87, 87),
                                            .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        btnAplicar.FlatAppearance.BorderSize = 0
        Dim btnCerrar As New Button With {.Text = "Cancelar", .Size = New Size(90, 32),
                                           .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand,
                                           .DialogResult = DialogResult.Cancel}
        AddHandler botones.Resize, Sub(s, e)
                                       btnCerrar.Location = New Point(botones.Width - 106, 10)
                                       btnAplicar.Location = New Point(botones.Width - 228, 10)
                                   End Sub
        AddHandler btnAplicar.Click, AddressOf Aplicar_Click
        botones.Controls.AddRange({btnExportar, btnAplicar, btnCerrar})
        Me.AcceptButton = btnAplicar
        Me.CancelButton = btnCerrar

        Me.Controls.Add(_grid)
        Me.Controls.Add(modo)
        Me.Controls.Add(botones)
        Me.Controls.Add(filtros)
        Me.Controls.Add(top)
    End Sub

    Private Sub RefrescarResumen()
        If _resultado Is Nothing Then Return
        Dim porMq = _resultado.Vigas.GroupBy(Function(v) If(v.Dto_MatchQuality, "").ToLowerInvariant()).ToDictionary(Function(g) g.Key, Function(g) g.Count())
        Dim porConf = _resultado.Vigas.GroupBy(Function(v) If(v.Dto_Confianza, "").ToLowerInvariant()).ToDictionary(Function(g) g.Key, Function(g) g.Count())
        Dim empareja = _resultado.Vigas.Where(Function(v) v.Frame IsNot Nothing).Count()
        Dim totalJson = _resultado.Vigas.Count

        Dim sb As New Text.StringBuilder()
        sb.AppendLine($"Fuente: {Path.GetFileName(_rutaJson)}  ·  Estructura: {_resultado.Dto?.Estructura}  ·  ETABS: {Path.GetFileName(If(_resultado.Dto?.ModeloOrigen?.Etabs, ""))}")
        sb.AppendLine($"Emparejadas: {empareja} de {totalJson}   ·   en ARCO sin JSON: {_resultado.VigasEnARCOSinJSON.Count}")
        sb.AppendLine($"Match: " & String.Join(" · ", {"exacto", "dividido", "compuesto", "por_coordenadas", "parcial", "ambiguo"}.
                      Select(Function(k) $"{k} {ValorO(porMq, k)}")))
        sb.AppendLine($"Confianza: alta {ValorO(porConf, "alta")} · media {ValorO(porConf, "media")} · baja {ValorO(porConf, "baja")}")
        _lblResumen.Text = sb.ToString()
    End Sub

    Private Shared Function ValorO(d As Dictionary(Of String, Integer), k As String) As Integer
        Dim n As Integer = 0
        d.TryGetValue(k, n)
        Return n
    End Function

    Private Sub RefrescarGrilla()
        If _grid Is Nothing OrElse _resultado Is Nothing Then Return
        _grid.Rows.Clear()
        For Each v In _resultado.Vigas
            If Not PasaFiltros(v) Then Continue For
            Dim idx = _grid.Rows.Add(New Object() {
                v.Dto?.Story, v.Dto?.Label, v.Dto_MatchQuality, v.Dto_Confianza,
                v.Accion.ToString(), ComponerMotivo(v)
            })
            TeñirFila(_grid.Rows(idx), v)
        Next
    End Sub

    Private Function PasaFiltros(v As VigaMatchInfo) As Boolean
        Dim mq = If(v.Dto_MatchQuality, "").ToLowerInvariant()
        Dim conf = If(v.Dto_Confianza, "").ToLowerInvariant()
        If mq = "por_coordenadas" AndAlso Not _chkPorCoord.Checked Then Return False
        If mq = "parcial" AndAlso Not _chkParcial.Checked Then Return False
        If conf = "baja" AndAlso Not _chkBaja.Checked Then Return False
        Return True
    End Function

    Private Shared Function ComponerMotivo(v As VigaMatchInfo) As String
        Dim partes As New List(Of String)
        If Not String.IsNullOrWhiteSpace(v.Motivo) Then partes.Add(v.Motivo)
        If v.Frame IsNot Nothing AndAlso v.Frame.Ref_Modificado Then partes.Add("ya editado en ARCO")
        If v.Dto?.Banderas IsNot Nothing AndAlso v.Dto.Banderas.Count > 0 Then partes.Add("banderas: " & String.Join(", ", v.Dto.Banderas))
        If v.Dto?.Notas IsNot Nothing AndAlso v.Dto.Notas.Count > 0 Then partes.Add(String.Join("; ", v.Dto.Notas))
        Return String.Join(" · ", partes)
    End Function

    Private Shared Sub TeñirFila(fila As DataGridViewRow, v As VigaMatchInfo)
        Select Case v.Accion
            Case AccionImport.Omitir : fila.DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245)
            Case AccionImport.Revisar : fila.DefaultCellStyle.BackColor = Color.FromArgb(255, 243, 205) ' amber
            Case AccionImport.Importar
                If v.Frame IsNot Nothing AndAlso v.Frame.Ref_Modificado Then
                    fila.DefaultCellStyle.BackColor = Color.FromArgb(235, 244, 255)   ' azul suave: tiene refuerzo editable
                End If
        End Select
    End Sub

    Private Sub Exportar_Click(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog() With {
            .Title = "Exportar informe de importación de refuerzo",
            .Filter = "Excel (*.xlsx)|*.xlsx",
            .FileName = $"Refuerzo_Vigas_{If(_resultado?.Dto?.Estructura, "")}_{Date.Now:yyyyMMdd}.xlsx"
        }
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                RefuerzoImportExcelService.Exportar(_resultado, _rutaJson, dlg.FileName)
                MessageBox.Show("Informe exportado a:" & Environment.NewLine & dlg.FileName,
                                "Exportación completada", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                Logger.Error(ex, "Form_09_ImportarRefuerzo.Exportar", dlg.FileName)
                MessageBox.Show("No se pudo exportar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub Aplicar_Click(sender As Object, e As EventArgs)
        Opciones.SobrescribirConValor = _rdoSobrescribir.Checked
        Opciones.SobrescribirRefModificado = _chkRespetarRefMod.Checked
        Opciones.IncluirPorCoordenadasYParcial = _chkPorCoord.Checked OrElse _chkParcial.Checked
        Opciones.IncluirConfianzaBaja = _chkBaja.Checked
        Opciones.ImportarRamasColumnas = False   ' este form es para vigas; ramas de columna no aplica
        Me.Estadisticas = RefuerzoImportService.Aplicar(_resultado, Opciones)
        MessageBox.Show($"Vigas aplicadas: {Estadisticas.VigasAplicadas}" & Environment.NewLine &
                        $"Celdas sobrescritas: {Estadisticas.CeldasSobrescritas}" & Environment.NewLine &
                        $"Barras no importables: {Estadisticas.CeldasNoImportables}",
                        "Importación completada", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

End Class
