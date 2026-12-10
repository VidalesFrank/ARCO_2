Imports System.Diagnostics

''' <summary>
''' Diálogo para capturar las opciones del "Informe de Estado del Proyecto" (revisión conceptual/
''' preliminar de Muros: densidad, derivas, ALR, muros protagónicos, espesores, factor de forma) y
''' generarlo en .docx — ver <see cref="InformeEstadoMurosService"/>. Sigue el mismo patrón de
''' construcción por código que <see cref="Form_Reporte_Revision"/>.
''' </summary>
Public Class Form_InformeEstadoMuros
    Inherits Form

    Private ReadOnly _proyecto As Proyecto

    ' Información general
    Private _txtNombre As TextBox
    Private _txtDireccion As TextBox
    Private _txtPropietario As TextBox
    Private _txtSistema As TextBox
    Private _txtPisos As TextBox
    Private _txtArea As TextBox
    Private _txtElaboradoPor As TextBox
    Private _txtRevisadoPor As TextBox
    Private _dtpFecha As DateTimePicker
    Private _txtCodigo As TextBox

    ' Checklists
    Private _filasInfoRecibida As New List(Of (Estado As ComboBox, Observ As TextBox))
    Private _filasAvance As New List(Of (Estado As ComboBox, Observ As TextBox))
    Private _cargandoChecklists As Boolean

    ' Análisis conceptual
    Private _txtObsDensidad As TextBox
    Private _txtObsDerivas As TextBox
    Private _txtObsALR As TextBox
    Private _txtObsProtagonicos As TextBox
    Private _txtObsEspesores As TextBox
    Private _txtObsResumenALR As TextBox
    Private _txtObsFactorForma As TextBox
    Private _datos As DatosInformeEstado

    ' Recomendaciones
    Private _txtRecomendaciones As TextBox

    ' Derivas: el perfil que va al informe (editable)
    Private _perfil As PerfilDerivasInforme
    Private _gridDerivas As DataGridView
    Private _picDerivas As PictureBox
    Private _numLimE As NumericUpDown
    Private _numLimA As NumericUpDown
    Private _txtSustento As TextBox
    Private _lblFuenteDerivas As Label
    Private _cmbPerfil As ComboBox
    Private _clavesPerfil As New List(Of String)
    Private _chkIncluirElastica As CheckBox
    Private _chkIncluirAgrietada As CheckBox
    Private _cargandoDerivas As Boolean

    Private _lblEstado As Label

    Private Shared ReadOnly OpcionesEstadoRecibida() As String = {"Recibido", "Parcial", "Pendiente"}
    Private Shared ReadOnly OpcionesEstadoAvance() As String = {"Completo", "En proceso", "Pendiente"}
    Private Shared ReadOnly DetallesInfoRecibida() As String = {"Planos Arquitectónicos", "Planos Estructurales", "Memorias de cálculo", "Estudio de suelos"}
    Private Shared ReadOnly DetallesAvance() As String = {"Modelo estructural", "Análisis dinámico", "Verificación de derivas", "Verificación de diseño de elementos estructurales"}

    ' =========================================================================
    Public Shared Sub Mostrar(proyecto As Proyecto)
        Using frm As New Form_InformeEstadoMuros(proyecto)
            frm.ShowDialog()
        End Using
    End Sub

    Public Sub New(proyecto As Proyecto)
        _proyecto = proyecto
        BuildUI()
        PrellenarDesdeProyecto()
    End Sub

    ' =========================================================================
    '  UI
    ' =========================================================================
    Private Sub BuildUI()
        Me.Text = "Reporte Inicial de Muros"
        Me.Size = New Size(760, 720)
        Me.MinimumSize = New Size(640, 520)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.Sizable
        Me.Font = New Font("Segoe UI", 9)
        Me.BackColor = Color.FromArgb(245, 245, 248)

        ' ── Encabezado ───────────────────────────────────────────────────────
        Dim panelTop As New Panel With {.Dock = DockStyle.Top, .Height = 60, .BackColor = Color.FromArgb(87, 87, 87)}
        Dim lblTit As New Label With {
            .Text = "  Reporte Inicial de Muros — EstrucMed",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI Semibold", 12, FontStyle.Bold),
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft
        }
        panelTop.Controls.Add(lblTit)

        ' ── Pestañas ────────────────────────────────────────────────────────
        Dim tabs As New TabControl With {.Dock = DockStyle.Fill, .Font = New Font("Segoe UI", 9)}
        tabs.TabPages.Add(ConstruirTabGeneral())
        tabs.TabPages.Add(ConstruirTabChecklists())
        tabs.TabPages.Add(ConstruirTabDerivas())
        tabs.TabPages.Add(ConstruirTabAnalisisConceptual())
        tabs.TabPages.Add(ConstruirTabRecomendaciones())

        ' ── Botones inferiores ────────────────────────────────────────────────
        Dim panelBot As New Panel With {.Dock = DockStyle.Bottom, .Height = 52, .BackColor = Color.FromArgb(240, 240, 244)}
        _lblEstado = New Label With {
            .Text = "",
            .Font = New Font("Segoe UI", 9, FontStyle.Italic),
            .ForeColor = Color.FromArgb(87, 87, 87),
            .AutoSize = True,
            .Location = New Point(12, 18)
        }
        Dim btnGenerar As New Button With {
            .Text = "  Generar reporte…",
            .Size = New Size(160, 32),
            .Font = New Font("Segoe UI Semibold", 9, FontStyle.Bold),
            .ForeColor = Color.White,
            .BackColor = Color.FromArgb(87, 87, 87),
            .FlatStyle = FlatStyle.Flat,
            .Cursor = Cursors.Hand
        }
        btnGenerar.FlatAppearance.BorderSize = 0
        Dim btnCerrar As New Button With {
            .Text = "Cerrar",
            .Size = New Size(80, 32),
            .FlatStyle = FlatStyle.Flat,
            .Cursor = Cursors.Hand,
            .DialogResult = DialogResult.Cancel
        }
        AddHandler panelBot.Resize, Sub(s, e)
                                        btnCerrar.Location = New Point(panelBot.Width - 96, 10)
                                        btnGenerar.Location = New Point(panelBot.Width - 268, 10)
                                    End Sub
        AddHandler btnGenerar.Click, AddressOf Generar_Click
        panelBot.Controls.AddRange({btnGenerar, btnCerrar, _lblEstado})
        Me.CancelButton = btnCerrar

        Me.Controls.Add(tabs)
        Me.Controls.Add(panelTop)
        Me.Controls.Add(panelBot)
    End Sub

    Private Function EtiquetaCampo(texto As String, x As Integer, y As Integer) As Label
        Return New Label With {
            .Text = texto,
            .Font = New Font("Segoe UI Semibold", 9, FontStyle.Bold),
            .ForeColor = Color.FromArgb(87, 87, 87),
            .Location = New Point(x, y),
            .AutoSize = True
        }
    End Function

    Private Function ConstruirTabGeneral() As TabPage
        Dim tab As New TabPage("Información General") With {.BackColor = Color.White}
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(16), .AutoScroll = True}
        Dim y As Integer = 8
        Dim controles As New List(Of Control)

        Dim CrearCampo = Function(etiqueta As String, ancho As Integer) As TextBox
                             controles.Add(EtiquetaCampo(etiqueta, 0, y))
                             y += 20
                             Dim caja As New TextBox With {.Location = New Point(0, y), .Width = ancho}
                             controles.Add(caja)
                             y += 32
                             Return caja
                         End Function

        _txtNombre = CrearCampo("Nombre del proyecto", 620)
        _txtDireccion = CrearCampo("Dirección", 620)
        _txtPropietario = CrearCampo("Propietario", 620)
        _txtSistema = CrearCampo("Sistema estructural", 620)

        controles.Add(EtiquetaCampo("Número de pisos", 0, y))
        controles.Add(EtiquetaCampo("Área en planta típica (m²)", 220, y))
        controles.Add(EtiquetaCampo("Fecha del reporte", 440, y))
        y += 20
        _txtPisos = New TextBox With {.Location = New Point(0, y), .Width = 190}
        _txtArea = New TextBox With {.Location = New Point(220, y), .Width = 190}
        _dtpFecha = New DateTimePicker With {.Location = New Point(440, y), .Width = 180, .Format = DateTimePickerFormat.Long}
        controles.AddRange({_txtPisos, _txtArea, _dtpFecha})
        y += 32

        controles.Add(New Label With {
            .Text = "El área se guarda en Información General y recalcula la densidad de muros (vacía = densidad sin dato).",
            .Location = New Point(0, y - 8), .AutoSize = True, .ForeColor = Color.FromArgb(120, 120, 120),
            .Font = New Font("Segoe UI", 8, FontStyle.Italic)})
        y += 14
        AddHandler _txtArea.Leave, Sub(s2, e2) AplicarArea()

        _txtElaboradoPor = CrearCampo("Elaborado por", 300)
        controles.Add(EtiquetaCampo("Revisado por (una persona por línea)", 320, y - 52))
        _txtRevisadoPor = New TextBox With {.Location = New Point(320, y - 32), .Width = 300, .Height = 40,
                                            .Multiline = True, .AcceptsReturn = True}
        controles.Add(_txtRevisadoPor)
        y += 16

        controles.Add(EtiquetaCampo("Código de proyecto", 0, y))
        y += 20
        _txtCodigo = New TextBox With {.Location = New Point(0, y), .Width = 200}
        controles.Add(_txtCodigo)

        panel.Controls.AddRange(controles.ToArray())
        tab.Controls.Add(panel)
        Return tab
    End Function

    Private Function ConstruirTabChecklists() As TabPage
        Dim tab As New TabPage("Info. Recibida y Avance") With {.BackColor = Color.White}
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(16), .AutoScroll = True}
        Dim y As Integer = 8
        Dim controles As New List(Of Control)

        controles.Add(New Label With {.Text = "Información recibida", .Font = New Font("Segoe UI Semibold", 10, FontStyle.Bold),
                                       .ForeColor = Color.FromArgb(87, 87, 87), .Location = New Point(0, y), .AutoSize = True})
        y += 26
        y = ConstruirFilasChecklist(controles, y, DetallesInfoRecibida, OpcionesEstadoRecibida, _filasInfoRecibida)

        y += 16
        controles.Add(New Label With {.Text = "Detalles de avance", .Font = New Font("Segoe UI Semibold", 10, FontStyle.Bold),
                                       .ForeColor = Color.FromArgb(87, 87, 87), .Location = New Point(0, y), .AutoSize = True})
        y += 26
        y = ConstruirFilasChecklist(controles, y, DetallesAvance, OpcionesEstadoAvance, _filasAvance)

        panel.Controls.AddRange(controles.ToArray())
        tab.Controls.Add(panel)
        Return tab
    End Function

    ''' <summary>Construye una fila (Detalle fijo + ComboBox Estado + TextBox Observaciones) por cada ítem,
    ''' y devuelve los controles editables en <paramref name="destino"/> en el mismo orden.</summary>
    Private Function ConstruirFilasChecklist(controles As List(Of Control), yInicial As Integer, detalles() As String,
                                              opcionesEstado() As String, destino As List(Of (Estado As ComboBox, Observ As TextBox))) As Integer
        Dim y As Integer = yInicial
        For Each detalle In detalles
            controles.Add(New Label With {.Text = detalle, .Location = New Point(0, y + 3), .Width = 260, .AutoSize = False})
            Dim cbo As New ComboBox With {.Location = New Point(265, y), .Width = 120, .DropDownStyle = ComboBoxStyle.DropDownList}
            cbo.Items.AddRange(opcionesEstado)
            cbo.SelectedIndex = opcionesEstado.Length - 1 ' "Pendiente" por defecto
            Dim txt As New TextBox With {.Location = New Point(395, y), .Width = 260}
            controles.Add(cbo)
            controles.Add(txt)
            destino.Add((cbo, txt))
            y += 30
        Next
        Return y
    End Function

    Private Function ConstruirTabDerivas() As TabPage
        Dim tab As New TabPage("Derivas") With {.BackColor = Color.White}
        Dim arriba As New Panel With {.Dock = DockStyle.Top, .Height = 168, .Padding = New Padding(12, 8, 12, 4)}
        _lblFuenteDerivas = New Label With {.Location = New Point(12, 40), .AutoSize = False, .Width = 700, .Height = 34,
                                            .Font = New Font("Segoe UI", 9)}
        Dim lblPerfil As New Label With {.Text = "Perfil:", .Location = New Point(12, 12), .AutoSize = True, .Font = New Font("Segoe UI Semibold", 9)}
        _cmbPerfil = New ComboBox With {.Location = New Point(60, 8), .Width = 420, .DropDownStyle = ComboBoxStyle.DropDownList, .Font = New Font("Segoe UI", 9)}
        AddHandler _cmbPerfil.SelectionChangeCommitted, Sub(s2, e2) CambiarPerfilDerivas()
        Dim btnJson As New Button With {.Text = "Importar JSON…", .Location = New Point(490, 7), .Width = 110, .Height = 26,
                                        .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnJson.Click, Sub(s2, e2) ImportarJsonDerivas()
        Dim btnRestablecer As New Button With {.Text = "Restablecer", .Location = New Point(606, 7), .Width = 90, .Height = 26,
                                               .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnRestablecer.Click, Sub(s2, e2) RestablecerDerivas()
        Dim nota As New Label With {.Text = "Derivas en %, valores crudos de ETABS (el 0,7 de A.6.4.1.2 va en el límite agrietado). Celda vacía = sin dato.",
                                    .Location = New Point(12, 76), .AutoSize = True, .ForeColor = Color.FromArgb(120, 120, 120),
                                    .Font = New Font("Segoe UI", 8, FontStyle.Italic)}
        _chkIncluirElastica = New CheckBox With {.Text = "Modelo elástico · límite (%)",
                                                   .Location = New Point(12, 102), .AutoSize = True, .Checked = True,
                                                   .Font = New Font("Segoe UI", 9)}
        _chkIncluirAgrietada = New CheckBox With {.Text = "Modelo agrietado · límite (%)",
                                                    .Location = New Point(290, 102), .AutoSize = True, .Checked = True,
                                                    .Font = New Font("Segoe UI", 9)}
        AddHandler _chkIncluirElastica.CheckedChanged, Sub(s2, e2) PersistirFlagsDerivas()
        AddHandler _chkIncluirAgrietada.CheckedChanged, Sub(s2, e2) PersistirFlagsDerivas()
        _numLimE = CrearLimite(New Point(205, 100))
        _numLimA = CrearLimite(New Point(490, 100))
        AddHandler _numLimE.ValueChanged, Sub(s2, e2) LimiteDerivaCambiado(False)
        AddHandler _numLimA.ValueChanged, Sub(s2, e2) LimiteDerivaCambiado(True)
        Dim btnNorma As New Button With {.Text = "Valores NSR-10", .Location = New Point(570, 99), .Width = 120, .Height = 26,
                                         .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnNorma.Click, Sub(s2, e2)
                                       GuardarLimitesDeriva(New MurosAlturaService.LimitesDeriva())
                                       MostrarLimitesDeriva()
                                   End Sub
        Dim lblSus As New Label With {.Text = "Sustento si cambia el límite:", .Location = New Point(12, 137), .AutoSize = True,
                                      .Font = New Font("Segoe UI", 9)}
        _txtSustento = New TextBox With {.Location = New Point(205, 134), .Width = 485, .Font = New Font("Segoe UI", 9)}
        Dim ayuda As New ToolTip()
        ayuda.SetToolTip(btnJson, "Archivo *.nsr10.arco.json del plugin NSR-10 para ETABS: trae los perfiles elástico y fisurado de cada modo.")
        ayuda.SetToolTip(btnRestablecer, "Descarta lo editado en la tabla y vuelve a leer el perfil elegido.")
        ayuda.SetToolTip(_txtSustento, "Por ejemplo: análisis no lineal adicional. Sale en la observación de derivas del reporte.")
        AddHandler tab.Disposed, Sub(s2, e2) ayuda.Dispose()
        AddHandler _txtSustento.Leave, Sub(s2, e2) LimiteDerivaCambiado(Nothing)
        arriba.Controls.AddRange({lblPerfil, _cmbPerfil, btnJson, btnRestablecer, _lblFuenteDerivas, nota, _chkIncluirElastica, _chkIncluirAgrietada,
                                  _numLimE, _numLimA, btnNorma, lblSus, _txtSustento})

        Dim split As New SplitContainer With {.Dock = DockStyle.Fill, .Orientation = Orientation.Vertical}
        _gridDerivas = New DataGridView With {
            .Dock = DockStyle.Fill, .AllowUserToAddRows = True, .AllowUserToDeleteRows = True, .RowHeadersWidth = 24,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, .BackgroundColor = Color.White,
            .BorderStyle = BorderStyle.None}
        For Each c In {"Piso", "Z (m)", "Deriva X", "Deriva Y", "Fisur. X", "Fisur. Y"}
            _gridDerivas.Columns.Add(c.Replace(" ", "").Replace("(", "").Replace(")", ""), c)
        Next
        _gridDerivas.Columns(0).FillWeight = 130
        AddHandler _gridDerivas.CellValueChanged, Sub(s2, e2) DerivasEditadas()   ' también al pegar (GridCopiarPegar)
        AddHandler _gridDerivas.UserDeletedRow, Sub(s2, e2) DerivasEditadas()
        GridCopiarPegar.Activar(_gridDerivas)
        _picDerivas = New PictureBox With {.Dock = DockStyle.Fill, .SizeMode = PictureBoxSizeMode.Zoom, .BackColor = Color.White}
        split.Panel1.Controls.Add(_gridDerivas)
        split.Panel2.Controls.Add(_picDerivas)
        AddHandler tab.Layout, Sub(s2, e2)
                                   If split.Width > 200 Then split.SplitterDistance = CInt(split.Width * 0.55)
                               End Sub
        tab.Controls.Add(split)
        tab.Controls.Add(arriba)
        Return tab
    End Function

    ''' <summary>Perfil inicial: el guardado en el proyecto si el ingeniero ya lo revisó; si no, el de ETABS.</summary>
    Private Sub CargarPerfilInicial()
        Dim guardado = _proyecto?.Elementos?.Muros?.PerfilDerivasInforme
        If guardado IsNot Nothing AndAlso guardado.Filas.Count > 0 Then
            _perfil = guardado.Clonar()
            _perfil.AplicarA(_datos)
        Else
            _perfil = PerfilDerivasInforme.DesdeDatos(_datos)
        End If
        LlenarComboPerfil()
        MostrarPerfil()
        CargarFlagsDerivas()
        MostrarLimitesDeriva()
    End Sub

    Private Shared Function CrearLimite(donde As Point) As NumericUpDown
        Return New NumericUpDown With {.Location = donde, .Width = 62, .DecimalPlaces = 2, .Increment = 0.05D, .Minimum = 0.1D, .Maximum = 10D,
                                       .TextAlign = HorizontalAlignment.Right, .Font = New Font("Segoe UI", 9)}
    End Function

    Private Sub MostrarLimitesDeriva()
        Dim lim = MurosAlturaService.LimitesDeriva.De(_proyecto?.Elementos?.Muros)
        Dim enRango = Function(n As NumericUpDown, v As Double) Math.Min(n.Maximum, Math.Max(n.Minimum, CDec(Math.Round(v * 100, 2))))
        _cargandoDerivas = True
        Try
            _numLimE.Value = enRango(_numLimE, lim.Elastico)
            _numLimA.Value = enRango(_numLimA, lim.Fisurado)
            If _txtSustento.Text.Trim() <> lim.Sustento Then _txtSustento.Text = lim.Sustento
        Finally
            _cargandoDerivas = False
        End Try
    End Sub

    ''' <summary>El ingeniero movió un límite (esAgrietado) o el sustento (Nothing). Mientras el agrietado no se
    ''' toque, sigue al elástico / 0.7.</summary>
    Private Sub LimiteDerivaCambiado(esAgrietado As Boolean?)
        If _cargandoDerivas Then Return
        Dim lim = MurosAlturaService.LimitesDeriva.De(_proyecto?.Elementos?.Muros)
        If esAgrietado.HasValue Then
            If esAgrietado.Value Then lim.FisuradoPropio = CDbl(_numLimA.Value) / 100 Else lim.Elastico = CDbl(_numLimE.Value) / 100
        End If
        lim.Sustento = _txtSustento.Text
        GuardarLimitesDeriva(lim)
        If esAgrietado.HasValue Then MostrarLimitesDeriva()
    End Sub

    ''' <summary>Guarda los límites en el proyecto y rehace vista previa y textos (no pisa lo editado a mano).</summary>
    Private Sub GuardarLimitesDeriva(lim As MurosAlturaService.LimitesDeriva)
        If _proyecto?.Elementos?.Muros Is Nothing Then Return
        lim.Guardar(_proyecto.Elementos.Muros)
        ActualizarTextosDeArco()
        DibujarPerfil()
    End Sub

    ''' <summary>Vuelca las flags IncluirDerivaElastica/Agrietada de cParametrosSismicos
    ''' a los checkboxes, protegiéndose de disparar PersistirFlagsDerivas durante la carga.</summary>
    Private Sub CargarFlagsDerivas()
        _cargandoDerivas = True
        Try
            Dim ps = _proyecto?.ParametrosSismicos
            _chkIncluirElastica.Checked = If(ps Is Nothing, True, ps.IncluirDerivaElastica)
            _chkIncluirAgrietada.Checked = If(ps Is Nothing, True, ps.IncluirDerivaAgrietada)
        Finally
            _cargandoDerivas = False
        End Try
    End Sub

    Private Sub PersistirFlagsDerivas()
        If _cargandoDerivas Then Return
        Dim ps = _proyecto?.ParametrosSismicos
        If ps Is Nothing Then Return
        ps.IncluirDerivaElastica = _chkIncluirElastica.Checked
        ps.IncluirDerivaAgrietada = _chkIncluirAgrietada.Checked
        ActualizarTextosDeArco()
        DibujarPerfil()
    End Sub

    ''' <summary>Opciones del selector: los modos que trajo el JSON del plugin, con sus máximos, y la tabla de ETABS.</summary>
    Private Sub LlenarComboPerfil()
        Dim ps = _proyecto?.ParametrosSismicos
        _clavesPerfil = PerfilesDeriva.Disponibles(ps)
        _clavesPerfil.Add(PerfilesDeriva.ETABS)
        _cmbPerfil.Items.Clear()
        For Each k In _clavesPerfil
            _cmbPerfil.Items.Add(PerfilesDeriva.Describir(k, ps))
        Next
        _cmbPerfil.SelectedIndex = _clavesPerfil.IndexOf(PerfilesDeriva.Elegido(_proyecto?.Elementos?.Muros, ps))
    End Sub

    ''' <summary>El ingeniero eligió otro perfil: se guarda en el proyecto y se rehacen tabla, vista previa y textos.</summary>
    Private Sub CambiarPerfilDerivas()
        Dim cm = _proyecto?.Elementos?.Muros
        If cm Is Nothing OrElse _cmbPerfil.SelectedIndex < 0 Then Return
        Dim clave = _clavesPerfil(_cmbPerfil.SelectedIndex)
        If clave = PerfilesDeriva.Elegido(cm, _proyecto.ParametrosSismicos) Then Return
        If _perfil IsNot Nothing AndAlso _perfil.Editado AndAlso
           MessageBox.Show(Me, "Al cambiar de perfil se pierden los valores editados en la tabla. ¿Continuar?", "Perfil de derivas",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then
            LlenarComboPerfil()
            Return
        End If
        cm.Opt_Deriva_Perfil = clave
        RestablecerDerivas()
    End Sub

    Private Sub ImportarJsonDerivas()
        If Not Form_ParametrosSismicosEdificio.PedirEImportar(Me, _proyecto) Then Return
        If _perfil IsNot Nothing AndAlso _perfil.Editado AndAlso
           MessageBox.Show(Me, "La tabla tiene valores editados a mano. ¿Reemplazarlos por el perfil importado?", "Perfil de derivas",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then
            LlenarComboPerfil()
            ActualizarTextosDeArco()
            DibujarPerfil()
            Return
        End If
        ' Quien importa quiere ver lo importado: si estaba en la tabla de ETABS, vuelve al automático.
        Dim cm = _proyecto.Elementos?.Muros
        If cm IsNot Nothing AndAlso cm.Opt_Deriva_Perfil = PerfilesDeriva.ETABS Then cm.Opt_Deriva_Perfil = ""
        RestablecerDerivas()
    End Sub

    ''' <summary>Vuelve a leer el perfil elegido (descarta lo editado) y rehace textos, sin pisar los editados a mano.</summary>
    Private Sub RestablecerDerivas()
        If _proyecto?.Elementos?.Muros IsNot Nothing Then _proyecto.Elementos.Muros.PerfilDerivasInforme = Nothing
        _perfil = Nothing
        ActualizarTextosDeArco()
        _perfil = PerfilDerivasInforme.DesdeDatos(_datos)
        LlenarComboPerfil()
        MostrarPerfil()
    End Sub

    Private Shared Function Celda(v As Double) As String
        Return If(Double.IsNaN(v), "", (v * 100).ToString("0.000"))
    End Function

    Private Sub MostrarPerfil()
        _cargandoDerivas = True
        _gridDerivas.Rows.Clear()
        For Each f In _perfil.Filas.OrderByDescending(Function(x) x.Z)
            _gridDerivas.Rows.Add(f.Piso, f.Z.ToString("0.00"), Celda(f.X), Celda(f.Y), Celda(f.CrX), Celda(f.CrY))
        Next
        _cargandoDerivas = False
        Dim origen As String
        If Not _perfil.TieneDatos Then
            origen = "Este perfil no tiene derivas. Importe el JSON del plugin, la tabla de desplazamientos (con Pier Forces) o " &
                     "Story Drifts en el menú Derivas, o escríbalas aquí."
        ElseIf _perfil.Editado Then
            origen = $"Perfil revisado por el ingeniero (guardado en el proyecto). Origen: {If(_perfil.Fuente = "", "ingresado a mano", _perfil.Fuente)}."
        Else
            origen = $"Leído del proyecto: {_perfil.Fuente}." &
                     If(_perfil.Filas.Any(Function(f) Not Double.IsNaN(f.CrX) OrElse Not Double.IsNaN(f.CrY)), "", " Sin derivas del modelo fisurado.")
        End If
        _lblFuenteDerivas.Text = origen
        DibujarPerfil()
    End Sub

    Private Sub DibujarPerfil()
        Dim img As Byte() = Nothing
        Try
            img = InformeEstadoMurosGraficos.Derivas(_datos, _proyecto?.ParametrosSismicos)
        Catch ex As Exception
            Logger.Error(ex, "Form_InformeEstadoMuros.DibujarPerfil")
        End Try
        Dim anterior = _picDerivas.Image
        _picDerivas.Image = If(img Is Nothing, Nothing, Image.FromStream(New IO.MemoryStream(img)))
        anterior?.Dispose()
    End Sub

    Private Shared Function LeerCelda(v As Object) As Double
        Dim x As Double
        If v Is Nothing OrElse Not MurosMacroService.LeerNumero(v.ToString(), x) Then Return Double.NaN
        Return x
    End Function

    Private Sub DerivasEditadas()
        If _cargandoDerivas Then Return
        If _perfil Is Nothing Then _perfil = New PerfilDerivasInforme()
        If _datos Is Nothing Then _datos = InformeEstadoMurosDatos.Recopilar(_proyecto)
        Dim filas As New List(Of FilaDerivaInforme)
        For Each r As DataGridViewRow In _gridDerivas.Rows
            If r.IsNewRow Then Continue For
            Dim piso = If(r.Cells(0).Value, "").ToString().Trim()
            Dim z = LeerCelda(r.Cells(1).Value)
            If piso = "" AndAlso Double.IsNaN(z) Then Continue For
            filas.Add(New FilaDerivaInforme With {
                .Piso = piso, .Z = If(Double.IsNaN(z), 0, z),
                .X = LeerCelda(r.Cells(2).Value) / 100, .Y = LeerCelda(r.Cells(3).Value) / 100,
                .CrX = LeerCelda(r.Cells(4).Value) / 100, .CrY = LeerCelda(r.Cells(5).Value) / 100})
        Next
        Dim antes = TextosDeArco(_datos)
        _perfil.Filas = filas
        _perfil.Editado = True
        _perfil.AplicarA(_datos)
        If _proyecto?.Elementos?.Muros IsNot Nothing Then _proyecto.Elementos.Muros.PerfilDerivasInforme = _perfil.Clonar()
        _lblFuenteDerivas.Text = $"Perfil revisado por el ingeniero (se guarda con el proyecto). Origen: {If(_perfil.Fuente = "", "ingresado a mano", _perfil.Fuente)}."
        DibujarPerfil()
        PonerTextosNuevos(antes)
    End Sub

    ''' <summary>Pone los textos de ARCO con los datos actuales en los cuadros que siguen como ARCO los había dejado.</summary>
    Private Sub PonerTextosNuevos(antes As Dictionary(Of TextBox, String))
        For Each par In TextosDeArco(_datos)
            If antes Is Nothing OrElse par.Key.Text.Trim() = "" OrElse par.Key.Text = antes(par.Key) Then par.Key.Text = par.Value
        Next
    End Sub

    ''' <summary>Guarda el área en Información General y recalcula la densidad (y su texto).</summary>
    Private Sub AplicarArea()
        If _proyecto?.Info Is Nothing Then Return
        Dim a As Double
        If Not MurosMacroService.LeerNumero(_txtArea.Text, a) OrElse a <= 0 Then Return
        If Math.Abs(a - _proyecto.Info.Area) < 0.001 Then Return
        _proyecto.Info.Area = CSng(a)
        MurosMacroService.ActualizarDensidades(_proyecto.Elementos?.Muros, a)
        Dim perfil = _perfil
        _datos = InformeEstadoMurosDatos.Recopilar(_proyecto)
        If perfil IsNot Nothing AndAlso perfil.Editado Then perfil.AplicarA(_datos)
        _txtObsDensidad.Text = InformeEstadoMurosRedaccion.Densidad(_datos).Texto
    End Sub

    Private Function ConstruirTabAnalisisConceptual() As TabPage
        Dim tab As New TabPage("Análisis Conceptual") With {.BackColor = Color.White}
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(16), .AutoScroll = True}
        Dim y As Integer = 8
        Dim controles As New List(Of Control)

        controles.Add(New Label With {
            .Text = "ARCO redacta cada observación a partir de los datos del proyecto (densidad, derivas, ALR, " &
                    "muros protagónicos, espesores y factor de forma). Puede editar el texto; lo que quede aquí es lo que va al reporte.",
            .Location = New Point(0, y), .Width = 640, .Height = 36
        })
        y += 38
        Dim btnRestablecer As New Button With {.Text = "Restablecer textos de ARCO", .Location = New Point(0, y), .Width = 200, .Height = 26,
                                               .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnRestablecer.Click, Sub(s, e) LlenarTextosDeArco()
        controles.Add(btnRestablecer)
        Dim btnProt As New Button With {.Text = "Elegir muros protagónicos…", .Location = New Point(210, y), .Width = 200, .Height = 26,
                                        .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnProt.Click, Sub(s, e)
                                      If Form_Muros_Protagonicos.Abrir(Me, _proyecto) Then ActualizarTextosDeArco()
                                  End Sub
        Dim btnCond As New Button With {.Text = "Condiciones del proyecto…", .Location = New Point(420, y), .Width = 200, .Height = 26,
                                        .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnCond.Click, Sub(s, e)
                                      Using dlg As New Form_Muros_Opciones()
                                          If dlg.ShowDialog(Me) = DialogResult.OK Then ActualizarTextosDeArco()
                                      End Using
                                  End Sub
        controles.AddRange({btnProt, btnCond})
        y += 36

        Dim CrearObservacion = Function(etiqueta As String, alto As Integer) As TextBox
                                   controles.Add(EtiquetaCampo(etiqueta, 0, y))
                                   y += 20
                                   Dim caja As New TextBox With {.Location = New Point(0, y), .Width = 640, .Height = alto,
                                                                  .Multiline = True, .ScrollBars = ScrollBars.Vertical}
                                   controles.Add(caja)
                                   y += alto + 14
                                   Return caja
                               End Function

        _txtObsDensidad = CrearObservacion("Densidad de muros", 60)
        _txtObsDerivas = CrearObservacion("Variación de derivas en altura", 90)
        _txtObsALR = CrearObservacion("Relación de carga axial (ALR)", 90)
        _txtObsProtagonicos = CrearObservacion("Anexos — Determinación de los muros protagónicos", 80)
        _txtObsEspesores = CrearObservacion("Resumen — Espesor de muros", 70)
        _txtObsResumenALR = CrearObservacion("Resumen — ALR máxima por grupo", 60)
        _txtObsFactorForma = CrearObservacion("Resumen — Factor de forma y torsión", 110)

        panel.Controls.AddRange(controles.ToArray())
        tab.Controls.Add(panel)
        Return tab
    End Function

    Private Function ConstruirTabRecomendaciones() As TabPage
        Dim tab As New TabPage("Recomendaciones") With {.BackColor = Color.White}
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(16), .AutoScroll = True}
        Dim lbl = EtiquetaCampo("Análisis preliminar y recomendaciones (una viñeta por línea; ARCO propone las primeras)", 0, 8)
        _txtRecomendaciones = New TextBox With {
            .Location = New Point(0, 32), .Width = 640, .Height = 380,
            .Multiline = True, .ScrollBars = ScrollBars.Vertical, .AcceptsReturn = True
        }
        panel.Controls.AddRange({lbl, _txtRecomendaciones})
        tab.Controls.Add(panel)
        Return tab
    End Function

    ' =========================================================================
    '  Prellenado desde el proyecto ya calculado
    ' =========================================================================
    Private Sub PrellenarDesdeProyecto()
        If _proyecto?.Info Is Nothing Then Return
        Dim info = _proyecto.Info

        _txtNombre.Text = info.Nombre
        _txtDireccion.Text = info.Direccion
        _txtPropietario.Text = info.Propietario
        _txtCodigo.Text = If(info.Codigo, "")
        ' Info.NPisos no se asigna en ningún lado: los pisos salen de los muros.
        _datos = InformeEstadoMurosDatos.Recopilar(_proyecto)
        _txtPisos.Text = If(_datos.NPisos > 0, _datos.NPisos.ToString(), "")
        _txtArea.Text = If(info.Area > 0, info.Area.ToString("0.##"), "")
        _txtRevisadoPor.Text = "Ricardo León Bonett Díaz" & Environment.NewLine & "Andrés Felipe Serna"

        Try
            _txtSistema.Text = DirectorioSistemaEstructural.dSistemaEstructural(info.SistemaEstructural).NameSistema
        Catch
            _txtSistema.Text = ""
        End Try

        Try
            _txtElaboradoPor.Text = DirectorioResponsables.dResponsables(info.Persona_Responsable).NombreCompleto
        Catch
            _txtElaboradoPor.Text = ""
        End Try

        CargarPerfilInicial()
        LlenarTextosDeArco()
        AddHandler _txtDireccion.TextChanged, Sub(s, e) _lblEstado.Text = FaltantesPortada()
        _lblEstado.Text = FaltantesPortada()
        CargarChecklistsGuardados()
        EngancharPersistenciaChecklists()
    End Sub

    ''' <summary>Vuelca a los combos y textboxes el estado persistido en cMuros.Checklist*,
    ''' emparejando por Detalle. Si el proyecto no tiene nada guardado, respeta los defaults
    ''' que puso ConstruirFilasChecklist ("Pendiente"). Se ejecuta con _cargandoChecklists = True
    ''' para no disparar la persistencia durante la carga.</summary>
    Private Sub CargarChecklistsGuardados()
        _cargandoChecklists = True
        Try
            AplicarGuardado(DetallesInfoRecibida, _filasInfoRecibida, _proyecto?.Elementos?.Muros?.ChecklistInfoRecibida)
            AplicarGuardado(DetallesAvance, _filasAvance, _proyecto?.Elementos?.Muros?.ChecklistDetallesAvance)
        Finally
            _cargandoChecklists = False
        End Try
    End Sub

    Private Shared Sub AplicarGuardado(detalles() As String,
                                        filas As List(Of (Estado As ComboBox, Observ As TextBox)),
                                        guardado As List(Of ItemChecklistInforme))
        If guardado Is Nothing Then Return
        Dim porDetalle = guardado.Where(Function(it) it IsNot Nothing AndAlso Not String.IsNullOrEmpty(it.Detalle)) _
                                 .GroupBy(Function(it) it.Detalle) _
                                 .ToDictionary(Function(g) g.Key, Function(g) g.First(), StringComparer.OrdinalIgnoreCase)
        For i = 0 To detalles.Length - 1
            Dim item As ItemChecklistInforme = Nothing
            If Not porDetalle.TryGetValue(detalles(i), item) Then Continue For
            Dim fila = filas(i)
            Dim idx = fila.Estado.Items.IndexOf(If(item.Estado, ""))
            If idx >= 0 Then fila.Estado.SelectedIndex = idx
            fila.Observ.Text = If(item.Observaciones, "")
        Next
    End Sub

    ''' <summary>Conecta los eventos de cambio (combo + observación) para que cualquier edición
    ''' quede guardada en vivo en cMuros, igual que PerfilDerivasInforme.</summary>
    Private Sub EngancharPersistenciaChecklists()
        For Each fila In _filasInfoRecibida
            AddHandler fila.Estado.SelectedIndexChanged, Sub(s, e) PersistirInfoRecibida()
            AddHandler fila.Observ.TextChanged, Sub(s, e) PersistirInfoRecibida()
        Next
        For Each fila In _filasAvance
            AddHandler fila.Estado.SelectedIndexChanged, Sub(s, e) PersistirAvance()
            AddHandler fila.Observ.TextChanged, Sub(s, e) PersistirAvance()
        Next
    End Sub

    Private Sub PersistirInfoRecibida()
        If _cargandoChecklists OrElse _proyecto?.Elementos?.Muros Is Nothing Then Return
        _proyecto.Elementos.Muros.ChecklistInfoRecibida = LeerChecklist(DetallesInfoRecibida, _filasInfoRecibida)
    End Sub

    Private Sub PersistirAvance()
        If _cargandoChecklists OrElse _proyecto?.Elementos?.Muros Is Nothing Then Return
        _proyecto.Elementos.Muros.ChecklistDetallesAvance = LeerChecklist(DetallesAvance, _filasAvance)
    End Sub

    ''' <summary>Cuadro → redacción de ARCO con los datos dados (los que dependen de protagónicos y límites incluidos).</summary>
    Private Function TextosDeArco(d As DatosInformeEstado) As Dictionary(Of TextBox, String)
        Return New Dictionary(Of TextBox, String) From {
            {_txtObsDensidad, InformeEstadoMurosRedaccion.Densidad(d).Texto},
            {_txtObsDerivas, InformeEstadoMurosRedaccion.Derivas(d).Texto},
            {_txtObsALR, InformeEstadoMurosRedaccion.ALR(d).Texto},
            {_txtObsProtagonicos, InformeEstadoMurosRedaccion.Protagonicos(d)},
            {_txtObsEspesores, InformeEstadoMurosRedaccion.Espesores(d).Texto},
            {_txtObsResumenALR, InformeEstadoMurosRedaccion.ResumenALR(d).Texto},
            {_txtObsFactorForma, InformeEstadoMurosRedaccion.FactorForma(d).Texto},
            {_txtRecomendaciones, String.Join(Environment.NewLine, InformeEstadoMurosRedaccion.Recomendaciones(d))}}
    End Function

    ''' <summary>
    ''' Cambiaron los protagónicos o los límites: rehace los textos de ARCO y deja los que el ingeniero editó.
    ''' </summary>
    Private Sub ActualizarTextosDeArco()
        Dim antes = If(_datos Is Nothing, Nothing, TextosDeArco(_datos))
        _datos = InformeEstadoMurosDatos.Recopilar(_proyecto)
        If _perfil IsNot Nothing Then _perfil.AplicarA(_datos)
        PonerTextosNuevos(antes)
    End Sub

    ''' <summary>Pone en cada cuadro la redacción de ARCO (InformeEstadoMurosRedaccion).</summary>
    Private Sub LlenarTextosDeArco()
        If _datos Is Nothing Then _datos = InformeEstadoMurosDatos.Recopilar(_proyecto)
        If _perfil IsNot Nothing Then _perfil.AplicarA(_datos)
        For Each par In TextosDeArco(_datos)
            par.Key.Text = par.Value
        Next
    End Sub

    ''' <summary>Nombre por defecto propuesto en el SaveFileDialog: código y nombre del
    ''' proyecto + fecha. Quien analice ajusta el nombre final al exportar.</summary>
    Public Shared Function NombreArchivoPorDefecto(codigo As String, nombreProyecto As String, fecha As Date) As String
        Dim partes As New List(Of String) From {"Reporte_Inicial"}
        If Not String.IsNullOrWhiteSpace(codigo) Then partes.Add(LimpiarNombreArchivo(codigo.Trim()))
        If Not String.IsNullOrWhiteSpace(nombreProyecto) Then partes.Add(LimpiarNombreArchivo(nombreProyecto.Trim()))
        partes.Add(fecha.ToString("yyyyMMdd"))
        Return String.Join("_", partes)
    End Function

    Private Shared Function LimpiarNombreArchivo(s As String) As String
        Dim invalidos = IO.Path.GetInvalidFileNameChars()
        Dim sb As New Text.StringBuilder(s.Length)
        For Each c In s
            If Array.IndexOf(invalidos, c) >= 0 OrElse c = " "c Then
                sb.Append("_"c)
            Else
                sb.Append(c)
            End If
        Next
        Return sb.ToString()
    End Function

    ''' <summary>Datos del proyecto que dejan un hueco en la portada; "" si están todos.</summary>
    Private Function FaltantesPortada() As String
        Dim f As New List(Of String)
        If _proyecto?.Info?.Imagen Is Nothing Then f.Add("imagen del proyecto")
        If _txtDireccion.Text.Trim() = "" Then f.Add("dirección")
        Return If(f.Count = 0, "", "La portada sale sin " & String.Join(" ni ", f) & ".")
    End Function

    ' =========================================================================
    Private Sub Generar_Click(sender As Object, e As EventArgs)
        ' Persistir el código al proyecto antes de proponer el nombre, para que el .esm
        ' ya tenga el dato aunque el ingeniero cancele el SaveFileDialog.
        If _proyecto?.Info IsNot Nothing Then _proyecto.Info.Codigo = _txtCodigo.Text.Trim()

        Dim dlg As New SaveFileDialog With {
            .Title = "Guardar Reporte Inicial de Muros",
            .Filter = "Word (*.docx)|*.docx",
            .FileName = NombreArchivoPorDefecto(_txtCodigo.Text, _txtNombre.Text, _dtpFecha.Value)
        }
        If dlg.ShowDialog() <> DialogResult.OK Then Return

        Try
            _lblEstado.Text = "Generando reporte…"
            Me.Refresh()
            AplicarArea()

            Dim opciones As New OpcionesInformeEstadoMuros With {
                .Fecha = _dtpFecha.Value,
                .CodigoProyecto = _txtCodigo.Text.Trim(),
                .NombreProyecto = _txtNombre.Text.Trim(),
                .Direccion = _txtDireccion.Text.Trim(),
                .Propietario = _txtPropietario.Text.Trim(),
                .SistemaEstructural = _txtSistema.Text.Trim(),
                .NPisos = _txtPisos.Text.Trim(),
                .AreaPlanta = _txtArea.Text.Trim(),
                .ElaboradoPor = _txtElaboradoPor.Text.Trim(),
                .RevisadoPor = _txtRevisadoPor.Text.Trim(),
                .ObservacionDensidad = _txtObsDensidad.Text.Trim(),
                .ObservacionDerivas = _txtObsDerivas.Text.Trim(),
                .ObservacionALR = _txtObsALR.Text.Trim(),
                .ObservacionProtagonicos = _txtObsProtagonicos.Text.Trim(),
                .ObservacionEspesores = _txtObsEspesores.Text.Trim(),
                .ObservacionResumenALR = _txtObsResumenALR.Text.Trim(),
                .ObservacionFactorForma = _txtObsFactorForma.Text.Trim(),
                .AnalisisPreliminarRecomendaciones = _txtRecomendaciones.Text.Trim(),
                .ImagenProyecto = _proyecto?.Info?.Imagen,
                .PerfilDerivas = _perfil
            }

            opciones.InfoRecibida = LeerChecklist(DetallesInfoRecibida, _filasInfoRecibida)
            opciones.DetallesAvance = LeerChecklist(DetallesAvance, _filasAvance)

            InformeEstadoMurosService.GenerarInforme(_proyecto, opciones, dlg.FileName)

            _lblEstado.Text = "Reporte generado correctamente."
            Dim abrir = MessageBox.Show(If(FaltantesPortada() = "", "", FaltantesPortada() & Environment.NewLine & Environment.NewLine) &
                                        "¿Desea abrir el archivo ahora?", "Reporte generado",
                                        MessageBoxButtons.YesNo, MessageBoxIcon.Information)
            If abrir = DialogResult.Yes Then
                Process.Start(New ProcessStartInfo(dlg.FileName) With {.UseShellExecute = True})
            End If

        Catch ex As Exception
            _lblEstado.Text = "Error al generar el reporte."
            Logger.Error(ex, "Form_InformeEstadoMuros.Generar_Click")
            MessageBox.Show("Error: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Function LeerChecklist(detalles() As String, filas As List(Of (Estado As ComboBox, Observ As TextBox))) As List(Of ItemChecklistInforme)
        Dim resultado As New List(Of ItemChecklistInforme)
        For i = 0 To detalles.Length - 1
            resultado.Add(New ItemChecklistInforme With {
                .Detalle = detalles(i),
                .Estado = filas(i).Estado.SelectedItem?.ToString(),
                .Observaciones = filas(i).Observ.Text.Trim()
            })
        Next
        Return resultado
    End Function

End Class
