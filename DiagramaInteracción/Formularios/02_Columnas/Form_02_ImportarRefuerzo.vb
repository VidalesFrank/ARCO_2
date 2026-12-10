Imports System.IO

''' <summary>
''' Vista previa del importador de refuerzo para columnas (arco-refuerzo/1.0).
''' Idéntica en estructura a <see cref="Form_09_ImportarRefuerzo"/> pero con
''' columnas adicionales en la grilla para el mapeo de ramas (ramas_largo /
''' ramas_corto del plano y el valor propuesto después de la normalización
''' B ≤ H que hace el servicio). La marca "ramas giradas" se muestra en
''' amarillo (banderas) para que el ingeniero pueda confirmar.
'''
''' Se abre desde el menú de importación de Form_02_PagColumnas cuando el
''' ingeniero elige "Cargar refuerzo (JSON)…".
''' </summary>
Public Class Form_02_ImportarRefuerzo
    Inherits Form

    Private ReadOnly _proyecto As Proyecto
    Private ReadOnly _resultado As RefuerzoImportResultado
    Private ReadOnly _rutaJson As String

    Private _grid As DataGridView
    Private _lblResumen As Label
    Private _chkPorCoord As CheckBox, _chkParcial As CheckBox, _chkBaja As CheckBox
    Private _rdoSoloVacios As RadioButton, _rdoSobrescribir As RadioButton
    Private _chkRespetarRefMod As CheckBox, _chkImportarRamas As CheckBox, _chkCompletar As CheckBox

    Public Property Opciones As RefuerzoImportOpciones
    Public Property Estadisticas As RefuerzoImportEstadisticas

    ' =========================================================================
    Public Shared Function Mostrar(proyecto As Proyecto, owner As IWin32Window) As Boolean
        If proyecto?.Elementos?.Columnas?.Lista_Columnas Is Nothing OrElse proyecto.Elementos.Columnas.Lista_Columnas.Count = 0 Then
            MessageBox.Show("Importe primero las tablas de ETABS (Importar todo) del mismo modelo.",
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
                Logger.Error(ex, "Form_02_ImportarRefuerzo.Mostrar", dlg.FileName)
                MessageBox.Show("No se pudo leer el archivo:" & Environment.NewLine & ex.Message,
                                "Importación cancelada", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return False
            End Try

            Dim res = RefuerzoImportService.Emparejar(dto, proyecto)
            Using frm As New Form_02_ImportarRefuerzo(proyecto, res, dlg.FileName)
                If frm.ShowDialog(owner) <> DialogResult.OK Then Return False
                Logger.Info("Form_02_ImportarRefuerzo",
                            $"Fuente: {dlg.FileName} · columnas aplicadas={frm.Estadisticas?.ColumnasAplicadas}")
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
        ' Constructor sin parámetros para smoke test.
        _proyecto = New Proyecto()
        _resultado = New RefuerzoImportResultado()
        _rutaJson = ""
        Me.Opciones = New RefuerzoImportOpciones()
        BuildUI()
    End Sub

    ' =========================================================================
    Private Sub BuildUI()
        Me.Text = "Cargar refuerzo de columnas (JSON) — vista previa"
        Me.Size = New Size(1280, 640)
        Me.MinimumSize = New Size(920, 500)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.Sizable
        Me.Font = New Font("Segoe UI", 9)

        Dim top As New Panel With {.Dock = DockStyle.Top, .Height = 112, .BackColor = Color.FromArgb(245, 245, 248),
                                    .Padding = New Padding(12, 10, 12, 4)}
        _lblResumen = New Label With {.Dock = DockStyle.Fill, .TextAlign = ContentAlignment.TopLeft,
                                       .Font = New Font("Segoe UI", 9)}
        top.Controls.Add(_lblResumen)

        Dim filtros As New Panel With {.Dock = DockStyle.Top, .Height = 46, .Padding = New Padding(12, 8, 12, 8)}
        _chkPorCoord = New CheckBox With {.Text = "Incluir ""por_coordenadas""", .AutoSize = True, .Location = New Point(0, 6)}
        _chkParcial = New CheckBox With {.Text = "Incluir ""parcial""", .AutoSize = True, .Location = New Point(220, 6)}
        ' Marcada de entrada: sin ella quedaban columnas con pisos en cero (I2, San Fernando).
        ' Esos tramos se resaltan y se cuentan en el resumen para que el ingeniero los revise.
        _chkBaja = New CheckBox With {.Text = "Incluir confianza ""baja""", .Checked = True, .AutoSize = True, .Location = New Point(380, 6)}
        _chkCompletar = New CheckBox With {.Text = "Completar lo que el plano no trae con el tramo vecino", .Checked = True,
                                            .AutoSize = True, .Location = New Point(580, 6)}
        For Each chk In {_chkPorCoord, _chkParcial, _chkBaja, _chkCompletar}
            AddHandler chk.CheckedChanged, Sub(s, e)
                                               RefrescarResumen()
                                               RefrescarGrilla()
                                           End Sub
        Next
        filtros.Controls.AddRange({_chkPorCoord, _chkParcial, _chkBaja, _chkCompletar})

        _grid = New DataGridView With {.Dock = DockStyle.Fill, .ReadOnly = True,
                                        .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                                        .AllowUserToAddRows = False, .AllowUserToDeleteRows = False,
                                        .RowHeadersVisible = False, .BackgroundColor = Color.White,
                                        .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill}
        _grid.Columns.Add("Story", "Piso")
        _grid.Columns.Add("Label", "Label")
        _grid.Columns.Add("Tipo", "Match tipo")
        _grid.Columns.Add("Match", "Match")
        _grid.Columns.Add("Conf", "Confianza")
        _grid.Columns.Add("BxH", "B×H (plano)")
        _grid.Columns.Add("Bottom", "Barras Bottom")
        _grid.Columns.Add("Top", "Barras Top")
        _grid.Columns.Add("RamasPlano", "Ramas largo/corto (plano)")
        _grid.Columns.Add("RamasARCO", "Mapeado (ARCO B≤H)")
        _grid.Columns.Add("Accion", "Acción")
        _grid.Columns.Add("Motivo", "Motivo / Notas")
        _grid.Columns("Tipo").FillWeight = 90
        _grid.Columns("BxH").FillWeight = 90
        _grid.Columns("RamasPlano").FillWeight = 150
        _grid.Columns("RamasARCO").FillWeight = 150
        _grid.Columns("Motivo").FillWeight = 230

        Dim modo As New Panel With {.Dock = DockStyle.Bottom, .Height = 46, .Padding = New Padding(12, 8, 12, 4)}
        _rdoSoloVacios = New RadioButton With {.Text = "Solo llenar vacíos", .Checked = True, .AutoSize = True, .Location = New Point(0, 6)}
        _rdoSobrescribir = New RadioButton With {.Text = "Sobrescribir celdas con valor", .AutoSize = True, .Location = New Point(180, 6)}
        _chkRespetarRefMod = New CheckBox With {.Text = "Sobrescribir incluso lo editado manualmente",
                                                 .AutoSize = True, .Location = New Point(410, 6)}
        _chkImportarRamas = New CheckBox With {.Text = "Importar ramas", .Checked = True,
                                                .AutoSize = True, .Location = New Point(770, 6)}
        modo.Controls.AddRange({_rdoSoloVacios, _rdoSobrescribir, _chkRespetarRefMod, _chkImportarRamas})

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
        Dim porMq = _resultado.Columnas.GroupBy(Function(c) If(c.Dto_MatchQuality, "").ToLowerInvariant()).ToDictionary(Function(g) g.Key, Function(g) g.Count())
        Dim porConf = _resultado.Columnas.GroupBy(Function(c) If(c.Dto_Confianza, "").ToLowerInvariant()).ToDictionary(Function(g) g.Key, Function(g) g.Count())
        Dim empareja = _resultado.Columnas.Where(Function(c) c.Tramo IsNot Nothing).Count()
        Dim total = _resultado.Columnas.Count
        Dim conBarraNoImp = _resultado.Columnas.Where(Function(c) c.BarrasNoImportables).Count()

        Dim porStoryLabel = _resultado.Columnas.Where(Function(c) String.Equals(c.MatchTipo, "Story|Label", StringComparison.OrdinalIgnoreCase)).Count()
        Dim porVecino = _resultado.Columnas.Where(Function(c) c.MatchTipo = "Vecino").Count()
        Dim porElev = _resultado.Columnas.Where(Function(c) String.Equals(c.MatchTipo, "Elevacion", StringComparison.OrdinalIgnoreCase)).Count()

        Dim sb As New Text.StringBuilder()
        sb.AppendLine($"Fuente: {Path.GetFileName(_rutaJson)}  ·  Estructura: {_resultado.Dto?.Estructura}  ·  ETABS: {Path.GetFileName(If(_resultado.Dto?.ModeloOrigen?.Etabs, ""))}")
        sb.AppendLine($"Emparejadas: {empareja} de {total} (Story|Label: {porStoryLabel}, por elevación: {porElev}, por tramo vecino: {porVecino})  ·  en ARCO sin JSON: {_resultado.ColumnasEnARCOSinJSON.Count}  ·  con barras no importables (#9/#11): {conBarraNoImp}")
        sb.AppendLine("Match: " & String.Join(" · ", {"exacto", "dividido", "compuesto", "por_coordenadas", "parcial", "ambiguo"}.
                      Select(Function(k) $"{k} {ValorO(porMq, k)}")))
        sb.AppendLine($"Confianza: alta {ValorO(porConf, "alta")} · media {ValorO(porConf, "media")} · baja {ValorO(porConf, "baja")}")
        ' Lo que tiene refuerzo pero queda por fuera con los filtros actuales no puede pasar desapercibido.
        Dim op = LeerOpciones()
        Dim fuera = _resultado.Columnas.Where(Function(c) c.Accion = AccionImport.Importar) _
                                       .Select(Function(c) RefuerzoImportService.MotivoExclusion(c, op)) _
                                       .Where(Function(mot) mot <> "").GroupBy(Function(mot) mot).ToList()
        If fuera.Count > 0 Then
            sb.AppendLine($"⚠ NO se importarán {fuera.Sum(Function(g) g.Count())} tramos: " &
                          String.Join(" · ", fuera.Select(Function(g) $"{g.Key} {g.Count()}")) &
                          ". Marque la casilla correspondiente para incluirlos.")
        End If
        Dim porRevisar = _resultado.Columnas.Where(Function(c) EsConfianzaBaja(c) AndAlso c.Accion = AccionImport.Importar AndAlso
                                                       RefuerzoImportService.MotivoExclusion(c, op) = "").Count()
        If porRevisar > 0 Then sb.AppendLine($"Se importan {porRevisar} tramos de confianza baja (en amarillo): revíselos contra el plano.")
        _lblResumen.ForeColor = If(fuera.Count > 0, Color.FromArgb(160, 60, 0), Color.Black)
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
        Dim op = LeerOpciones()
        For Each c In _resultado.Columnas
            Dim excluido = If(c.Accion = AccionImport.Importar, RefuerzoImportService.MotivoExclusion(c, op), "")
            Dim idx = _grid.Rows.Add(New Object() {
                c.Dto?.Story, c.Dto?.Label, If(c.MatchTipo, ""), c.Dto_MatchQuality, c.Dto_Confianza,
                BxHTexto(c), RefuerzoImportService.TextoBarras(c.BarrasBottom(op)), RefuerzoImportService.TextoBarras(c.BarrasTop(op)),
                RamasPlanoTexto(c), RamasARCOTexto(c, op),
                If(excluido = "", c.Accion.ToString(), $"Omitir ({excluido})"), ComponerMotivo(c, op)
            })
            TeñirFila(_grid.Rows(idx), c, excluido <> "")
        Next
    End Sub

    Private Function LeerOpciones() As RefuerzoImportOpciones
        Return New RefuerzoImportOpciones With {
            .SobrescribirConValor = _rdoSobrescribir.Checked,
            .SobrescribirRefModificado = _chkRespetarRefMod.Checked,
            .IncluirPorCoordenadasYParcial = _chkPorCoord.Checked OrElse _chkParcial.Checked,
            .IncluirConfianzaBaja = _chkBaja.Checked,
            .ImportarRamasColumnas = _chkImportarRamas.Checked,
            .CompletarConVecino = _chkCompletar.Checked}
    End Function

    Private Shared Function EsConfianzaBaja(c As ColumnaMatchInfo) As Boolean
        Return String.Equals(c.Dto_Confianza, "baja", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function BxHTexto(c As ColumnaMatchInfo) As String
        Dim sp = c.Dto?.SeccionPlano
        If sp Is Nothing OrElse Not sp.BM.HasValue OrElse Not sp.HM.HasValue Then Return ""
        Return $"{sp.BM.Value:0.00} × {sp.HM.Value:0.00}"
    End Function

    Private Shared Function RamasPlanoTexto(c As ColumnaMatchInfo) As String
        Dim e = c.Dto?.Estribos
        If e Is Nothing OrElse Not e.RamasLargo.HasValue OrElse Not e.RamasCorto.HasValue Then Return ""
        Return $"{e.RamasLargo.Value} / {e.RamasCorto.Value}"
    End Function

    Private Shared Function RamasARCOTexto(c As ColumnaMatchInfo, op As RefuerzoImportOpciones) As String
        Dim e = c.RamasEfectivas(op)
        If e Is Nothing OrElse Not e.RamasLargo.HasValue OrElse Not e.RamasCorto.HasValue Then Return ""
        If c.Tramo Is Nothing Then Return ""
        Dim largo = e.RamasLargo.Value, corto = e.RamasCorto.Value
        If c.Tramo.B_Plano > 0 AndAlso c.Tramo.H_Plano > 0 AndAlso c.Tramo.B_Plano > c.Tramo.H_Plano Then
            Dim tmp = largo : largo = corto : corto = tmp
            Return $"{largo} / {corto}  (girado)"
        End If
        Return $"{largo} / {corto}"
    End Function

    Private Shared Function ComponerMotivo(c As ColumnaMatchInfo, op As RefuerzoImportOpciones) As String
        Dim partes As New List(Of String)
        If Not String.IsNullOrWhiteSpace(c.Motivo) Then partes.Add(c.Motivo)
        If op.CompletarConVecino AndAlso Not String.IsNullOrEmpty(c.OrigenCompletado) Then partes.Add("COMPLETADO: " & c.OrigenCompletado)
        If c.Columna IsNot Nothing AndAlso c.Columna.Ref_Modificado Then partes.Add("ya editado en ARCO")
        If c.BarrasNoImportables Then partes.Add("barras #9/#11 no importables (se omiten; el resto se aplica)")
        If c.Dto?.Banderas IsNot Nothing AndAlso c.Dto.Banderas.Count > 0 Then partes.Add("banderas: " & String.Join(", ", c.Dto.Banderas))
        If c.Dto?.Notas IsNot Nothing AndAlso c.Dto.Notas.Count > 0 Then partes.Add(String.Join("; ", c.Dto.Notas))
        Return String.Join(" · ", partes)
    End Function

    Private Shared Sub TeñirFila(fila As DataGridViewRow, c As ColumnaMatchInfo, excluido As Boolean)
        If excluido Then
            fila.DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245)
            fila.DefaultCellStyle.ForeColor = Color.FromArgb(160, 60, 0)
            Return
        End If
        Select Case c.Accion
            Case AccionImport.Omitir : fila.DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245)
            Case AccionImport.Revisar : fila.DefaultCellStyle.BackColor = Color.FromArgb(255, 243, 205)
            Case AccionImport.Importar
                Dim requirioGiro = c.Tramo IsNot Nothing AndAlso c.Tramo.B_Plano > c.Tramo.H_Plano
                If EsConfianzaBaja(c) Then
                    fila.DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 170)
                ElseIf c.MatchTipo = "Elevacion" OrElse Not String.IsNullOrEmpty(c.OrigenCompletado) Then
                    ' Cyan suave: emparejado por cotas o completado con el tramo vecino.
                    ' El dato no es lectura directa de ese piso; el ingeniero debe confirmar.
                    fila.DefaultCellStyle.BackColor = Color.FromArgb(220, 240, 245)
                ElseIf c.BarrasNoImportables OrElse requirioGiro Then
                    fila.DefaultCellStyle.BackColor = Color.FromArgb(255, 249, 220) ' amarillo pálido
                ElseIf c.Columna IsNot Nothing AndAlso c.Columna.Ref_Modificado Then
                    fila.DefaultCellStyle.BackColor = Color.FromArgb(235, 244, 255)
                End If
        End Select
    End Sub

    Private Sub Exportar_Click(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog() With {
            .Title = "Exportar informe de importación de refuerzo",
            .Filter = "Excel (*.xlsx)|*.xlsx",
            .FileName = $"Refuerzo_Columnas_{If(_resultado?.Dto?.Estructura, "")}_{Date.Now:yyyyMMdd}.xlsx"
        }
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                RefuerzoImportExcelService.Exportar(_resultado, _rutaJson, dlg.FileName)
                MessageBox.Show("Informe exportado a:" & Environment.NewLine & dlg.FileName,
                                "Exportación completada", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                Logger.Error(ex, "Form_02_ImportarRefuerzo.Exportar", dlg.FileName)
                MessageBox.Show("No se pudo exportar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub Aplicar_Click(sender As Object, e As EventArgs)
        Opciones = LeerOpciones()

        ' Pasamos _proyecto para que el servicio corra derivados (as, cuantía,
        ' distribución de barras) y el cálculo completo (DI, cortante, confinamiento,
        ' ALR) por columna, para que el ingeniero no tenga que entrar columna por
        ' columna a hacer click en Agregar y Calcular.
        Dim cursorPrevio = Cursor.Current
        Cursor.Current = Cursors.WaitCursor
        Try
            Me.Estadisticas = RefuerzoImportService.Aplicar(_resultado, Opciones, _proyecto)
        Finally
            Cursor.Current = cursorPrevio
        End Try

        Dim resumen As New Text.StringBuilder()
        resumen.AppendLine($"Columnas aplicadas: {Estadisticas.ColumnasAplicadas}")
        resumen.AppendLine($"Columnas recalculadas (DI + cortante + ALR): {Estadisticas.ColumnasRecalculadas}")
        resumen.AppendLine($"Celdas sobrescritas: {Estadisticas.CeldasSobrescritas}")
        resumen.AppendLine($"Barras no importables (#9/#11): {Estadisticas.CeldasNoImportables}")
        resumen.AppendLine($"Tramos completados con el tramo vecino: {Estadisticas.TramosCompletados}")
        If Estadisticas.TramosSinBarras.Count > 0 Then
            Const MAXIMO As Integer = 15
            resumen.AppendLine()
            resumen.AppendLine($"⚠ {Estadisticas.TramosSinBarras.Count} tramos siguen sin barras en Top o Bottom:")
            For Each t In Estadisticas.TramosSinBarras.Take(MAXIMO)
                resumen.AppendLine("   " & t)
            Next
            If Estadisticas.TramosSinBarras.Count > MAXIMO Then resumen.AppendLine($"   … y {Estadisticas.TramosSinBarras.Count - MAXIMO} más")
        End If
        If Not String.IsNullOrEmpty(Estadisticas.AvisoRecalculo) Then
            resumen.AppendLine()
            resumen.AppendLine(Estadisticas.AvisoRecalculo)
        End If
        MessageBox.Show(resumen.ToString(), "Importación completada", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

End Class
