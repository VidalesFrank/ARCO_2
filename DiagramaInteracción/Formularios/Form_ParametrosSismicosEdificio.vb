Imports ARCO.eNumeradores

''' <summary>
''' Diálogo para capturar los PARÁMETROS SÍSMICOS DEL EDIFICIO (NSR-10): zonificación y suelo,
''' coeficientes del sistema estructural, altura y periodos elástico/agrietado por dirección.
'''
''' Modelo de datos: <see cref="cParametrosSismicos"/>. Lo consumen el Reporte Inicial de Muros
''' (índice de rigidez y redacción), el espectro de diseño (Fase 3) y el export JSON (Fase 4).
'''
''' Construcción por código a propósito (sin Designer), igual que Form_InformeEstadoMuros:
''' facilita mantener layout consistente y evita conflictos de ramas en el .Designer.vb.
''' </summary>
Public Class Form_ParametrosSismicosEdificio
    Inherits Form

    Private ReadOnly _proyecto As Proyecto

    ' Zonificación y sistema
    Private _cboZAS As ComboBox, _cboNDE As ComboBox, _cboSE As ComboBox, _cboSuelo As ComboBox, _cboGU As ComboBox
    Private _txtAa As TextBox, _txtAv As TextBox, _txtFa As TextBox, _txtFv As TextBox
    Private _txtR0 As TextBox, _txtPhiA As TextBox, _txtPhiP As TextBox, _txtPhiR As TextBox
    Private _lblIDerivado As Label, _lblRDerivado As Label

    ' Periodos
    Private _txtH As TextBox, _txtCt As TextBox, _txtAlpha As TextBox, _txtCu As TextBox
    Private _txtTelX As TextBox, _txtTelY As TextBox, _txtTcrX As TextBox, _txtTcrY As TextBox
    Private _lblTa As Label, _lblCuTa As Label, _lblTDisX As Label, _lblTDisY As Label

    Private _lblEstado As Label
    Private _cargando As Boolean

    ' =========================================================================
    Public Shared Sub Mostrar(proyecto As Proyecto)
        Using frm As New Form_ParametrosSismicosEdificio(proyecto)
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
        Me.Text = "Parámetros Sísmicos del Edificio"
        Me.Size = New Size(720, 640)
        Me.MinimumSize = New Size(640, 520)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.Sizable
        Me.Font = New Font("Segoe UI", 9)
        Me.BackColor = Color.FromArgb(245, 245, 248)

        Dim panelTop As New Panel With {.Dock = DockStyle.Top, .Height = 56, .BackColor = Color.FromArgb(87, 87, 87)}
        panelTop.Controls.Add(New Label With {
            .Text = "  Parámetros Sísmicos del Edificio — EstrucMed",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI Semibold", 12, FontStyle.Bold),
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft})

        Dim tabs As New TabControl With {.Dock = DockStyle.Fill, .Font = New Font("Segoe UI", 9)}
        tabs.TabPages.Add(ConstruirTabZonificacion())
        tabs.TabPages.Add(ConstruirTabPeriodos())

        Dim panelBot As New Panel With {.Dock = DockStyle.Bottom, .Height = 52, .BackColor = Color.FromArgb(240, 240, 244)}
        _lblEstado = New Label With {.Location = New Point(12, 18), .AutoSize = True,
                                     .Font = New Font("Segoe UI", 9, FontStyle.Italic),
                                     .ForeColor = Color.FromArgb(87, 87, 87)}
        Dim btnGuardar As New Button With {.Text = "  Guardar", .Size = New Size(110, 32),
                                           .Font = New Font("Segoe UI Semibold", 9, FontStyle.Bold),
                                           .ForeColor = Color.White,
                                           .BackColor = Color.FromArgb(87, 87, 87),
                                           .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        btnGuardar.FlatAppearance.BorderSize = 0
        Dim btnCerrar As New Button With {.Text = "Cerrar", .Size = New Size(80, 32),
                                          .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand,
                                          .DialogResult = DialogResult.Cancel}
        AddHandler panelBot.Resize, Sub(s, e)
                                        btnCerrar.Location = New Point(panelBot.Width - 96, 10)
                                        btnGuardar.Location = New Point(panelBot.Width - 218, 10)
                                    End Sub
        AddHandler btnGuardar.Click, AddressOf Guardar_Click
        panelBot.Controls.AddRange({btnGuardar, btnCerrar, _lblEstado})
        Me.AcceptButton = btnGuardar
        Me.CancelButton = btnCerrar

        Me.Controls.Add(tabs)
        Me.Controls.Add(panelTop)
        Me.Controls.Add(panelBot)
    End Sub

    Private Function Etiqueta(texto As String, x As Integer, y As Integer, Optional ancho As Integer = 180) As Label
        Return New Label With {.Text = texto, .Location = New Point(x, y + 3), .Width = ancho,
                                .Font = New Font("Segoe UI Semibold", 9), .ForeColor = Color.FromArgb(87, 87, 87)}
    End Function

    Private Function CampoNumerico(x As Integer, y As Integer, ancho As Integer) As TextBox
        Return New TextBox With {.Location = New Point(x, y), .Width = ancho, .TextAlign = HorizontalAlignment.Right}
    End Function

    Private Function ConstruirTabZonificacion() As TabPage
        Dim tab As New TabPage("Zonificación y sistema") With {.BackColor = Color.White}
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(18), .AutoScroll = True}
        Dim c As New List(Of Control)
        Dim y = 10

        ' --- Importación opcional ---
        Dim btnImportar As New Button With {.Text = "Importar desde ETABS (JSON)…",
                                             .Location = New Point(0, y), .Size = New Size(230, 30),
                                             .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand,
                                             .Font = New Font("Segoe UI Semibold", 9, FontStyle.Bold),
                                             .BackColor = Color.FromArgb(230, 238, 245)}
        AddHandler btnImportar.Click, AddressOf ImportarJSON_Click
        c.Add(btnImportar)
        c.Add(New Label With {.Text = "Carga un *.nsr10.arco.json del plugin NSR-10 para ETABS.",
                               .Location = New Point(240, y + 7), .AutoSize = True,
                               .ForeColor = Color.FromArgb(120, 120, 120),
                               .Font = New Font("Segoe UI", 8, FontStyle.Italic)})
        y += 42

        ' --- Amenaza sísmica ---
        c.Add(SubtituloGrupo("Amenaza sísmica (NSR-10 A.2)", y)) : y += 28
        c.Add(Etiqueta("Zona amenaza sísmica (ZAS)", 0, y))
        _cboZAS = New ComboBox With {.Location = New Point(220, y), .Width = 170, .DropDownStyle = ComboBoxStyle.DropDownList}
        _cboZAS.Items.AddRange(New Object() {eAMZ.ALTA, eAMZ.INTERMEDIA, eAMZ.BAJA})
        c.Add(_cboZAS) : y += 32

        c.Add(Etiqueta("Aa (horizontal, pico efectivo)", 0, y))
        _txtAa = CampoNumerico(220, y, 80) : c.Add(_txtAa)
        c.Add(Etiqueta("Av (velocidad efectiva)", 320, y))
        _txtAv = CampoNumerico(500, y, 80) : c.Add(_txtAv) : y += 32

        c.Add(Etiqueta("Tipo de suelo", 0, y))
        _cboSuelo = New ComboBox With {.Location = New Point(220, y), .Width = 170, .DropDownStyle = ComboBoxStyle.DropDownList}
        _cboSuelo.Items.AddRange(New Object() {eGrupoSuelo.A, eGrupoSuelo.B, eGrupoSuelo.C, eGrupoSuelo.D, eGrupoSuelo.E, eGrupoSuelo.F})
        c.Add(_cboSuelo) : y += 32

        c.Add(Etiqueta("Fa (amplificación corto)", 0, y))
        _txtFa = CampoNumerico(220, y, 80) : c.Add(_txtFa)
        c.Add(Etiqueta("Fv (amplificación largo)", 320, y))
        _txtFv = CampoNumerico(500, y, 80) : c.Add(_txtFv) : y += 32

        ' --- Importancia ---
        y += 8
        c.Add(SubtituloGrupo("Grupo de uso e importancia (A.2.5)", y)) : y += 28
        c.Add(Etiqueta("Grupo de uso", 0, y))
        _cboGU = New ComboBox With {.Location = New Point(220, y), .Width = 170, .DropDownStyle = ComboBoxStyle.DropDownList}
        _cboGU.Items.AddRange(New Object() {eGrupoUso.I, eGrupoUso.II, eGrupoUso.III, eGrupoUso.IV})
        c.Add(_cboGU)
        _lblIDerivado = New Label With {.Location = New Point(400, y + 3), .Width = 240, .AutoSize = False,
                                        .Font = New Font("Segoe UI", 9, FontStyle.Italic),
                                        .ForeColor = Color.FromArgb(120, 120, 120)}
        c.Add(_lblIDerivado) : y += 36
        AddHandler _cboGU.SelectedIndexChanged, Sub(s, e) RefrescarI()

        ' --- Sistema estructural y R ---
        y += 8
        c.Add(SubtituloGrupo("Sistema estructural (A.3) — R = R₀·φa·φp·φr", y)) : y += 28
        c.Add(Etiqueta("Sistema estructural", 0, y))
        _cboSE = New ComboBox With {.Location = New Point(220, y), .Width = 170, .DropDownStyle = ComboBoxStyle.DropDownList}
        _cboSE.Items.AddRange(New Object() {eSistemaEstructural.Porticos, eSistemaEstructural.Combinado, eSistemaEstructural.MCR})
        c.Add(_cboSE)
        c.Add(Etiqueta("Capacidad (NDE)", 400, y))
        _cboNDE = New ComboBox With {.Location = New Point(530, y), .Width = 100, .DropDownStyle = ComboBoxStyle.DropDownList}
        _cboNDE.Items.AddRange(New Object() {eDisipasion.DES, eDisipasion.DMO, eDisipasion.DMI})
        c.Add(_cboNDE) : y += 32
        AddHandler _cboSE.SelectedIndexChanged, Sub(s, e) SugerirCtAlpha()

        c.Add(Etiqueta("R₀ (básico)", 0, y))
        _txtR0 = CampoNumerico(220, y, 80) : c.Add(_txtR0)
        c.Add(Etiqueta("φa (altura)", 320, y))
        _txtPhiA = CampoNumerico(500, y, 80) : c.Add(_txtPhiA) : y += 32
        c.Add(Etiqueta("φp (planta)", 0, y))
        _txtPhiP = CampoNumerico(220, y, 80) : c.Add(_txtPhiP)
        c.Add(Etiqueta("φr (redundancia)", 320, y))
        _txtPhiR = CampoNumerico(500, y, 80) : c.Add(_txtPhiR) : y += 32

        _lblRDerivado = New Label With {.Location = New Point(0, y + 4), .Width = 640, .AutoSize = False, .Height = 20,
                                        .Font = New Font("Segoe UI Semibold", 9),
                                        .ForeColor = Color.FromArgb(50, 110, 70)}
        c.Add(_lblRDerivado) : y += 24
        For Each txt In New TextBox() {_txtR0, _txtPhiA, _txtPhiP, _txtPhiR}
            AddHandler txt.TextChanged, Sub(s, e) RefrescarR()
        Next

        panel.Controls.AddRange(c.ToArray())
        tab.Controls.Add(panel)
        Return tab
    End Function

    Private Function ConstruirTabPeriodos() As TabPage
        Dim tab As New TabPage("Periodos") With {.BackColor = Color.White}
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(18), .AutoScroll = True}
        Dim c As New List(Of Control)
        Dim y = 10

        c.Add(SubtituloGrupo("Altura y periodo aproximado Ta (A.4.2-1)", y)) : y += 28

        c.Add(Etiqueta("Altura H (m)", 0, y))
        _txtH = CampoNumerico(220, y, 100) : c.Add(_txtH)
        Dim btnAutoH As New Button With {.Text = "Del modelo", .Location = New Point(330, y - 1), .Width = 100, .Height = 26,
                                          .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnAutoH.Click, Sub(s, e) _txtH.Text = AlturaDelModelo().ToString("0.##", Globalization.CultureInfo.InvariantCulture)
        c.Add(btnAutoH) : y += 32

        c.Add(Etiqueta("Ct", 0, y))
        _txtCt = CampoNumerico(220, y, 80) : c.Add(_txtCt)
        c.Add(Etiqueta("α", 320, y))
        _txtAlpha = CampoNumerico(500, y, 80) : c.Add(_txtAlpha) : y += 32

        c.Add(Etiqueta("Cu (A.4.2-2)", 0, y))
        _txtCu = CampoNumerico(220, y, 80) : c.Add(_txtCu)
        Dim btnAutoCu As New Button With {.Text = "Sugerir", .Location = New Point(330, y - 1), .Width = 100, .Height = 26,
                                           .FlatStyle = FlatStyle.Flat, .Cursor = Cursors.Hand}
        AddHandler btnAutoCu.Click, Sub(s, e) SugerirCu()
        c.Add(btnAutoCu) : y += 32

        _lblTa = Resaltado("Ta = — s   ·   Cu·Ta = — s", 0, y) : c.Add(_lblTa) : y += 30
        For Each txt In New TextBox() {_txtH, _txtCt, _txtAlpha, _txtCu}
            AddHandler txt.TextChanged, Sub(s, e) RefrescarTa()
        Next

        y += 10
        c.Add(SubtituloGrupo("Periodos analíticos del modelo", y)) : y += 28
        c.Add(New Label With {.Text = "Periodo elástico (modelo sin fisurar, E·Iᵍ) — opcional.",
                               .Location = New Point(0, y), .AutoSize = True,
                               .ForeColor = Color.FromArgb(120, 120, 120),
                               .Font = New Font("Segoe UI", 8, FontStyle.Italic)}) : y += 18
        c.Add(Etiqueta("Tₑₗ X (s)", 0, y))
        _txtTelX = CampoNumerico(220, y, 100) : c.Add(_txtTelX)
        c.Add(Etiqueta("Tₑₗ Y (s)", 340, y))
        _txtTelY = CampoNumerico(500, y, 100) : c.Add(_txtTelY) : y += 32

        c.Add(New Label With {.Text = "Periodo agrietado (modelo fisurado, E·I_cr) — base del índice de rigidez del Reporte.",
                               .Location = New Point(0, y), .AutoSize = True,
                               .ForeColor = Color.FromArgb(120, 120, 120),
                               .Font = New Font("Segoe UI", 8, FontStyle.Italic)}) : y += 18
        c.Add(Etiqueta("T_cr X (s)", 0, y))
        _txtTcrX = CampoNumerico(220, y, 100) : c.Add(_txtTcrX)
        c.Add(Etiqueta("T_cr Y (s)", 340, y))
        _txtTcrY = CampoNumerico(500, y, 100) : c.Add(_txtTcrY) : y += 32

        _lblTDisX = Resaltado("T diseño X = min(T, Cu·Ta) = — s", 0, y) : c.Add(_lblTDisX) : y += 22
        _lblTDisY = Resaltado("T diseño Y = min(T, Cu·Ta) = — s", 0, y) : c.Add(_lblTDisY) : y += 28
        For Each txt In New TextBox() {_txtTelX, _txtTelY, _txtTcrX, _txtTcrY}
            AddHandler txt.TextChanged, Sub(s, e) RefrescarTDiseno()
        Next

        panel.Controls.AddRange(c.ToArray())
        tab.Controls.Add(panel)
        Return tab
    End Function

    Private Function SubtituloGrupo(texto As String, y As Integer) As Label
        Return New Label With {.Text = texto, .Location = New Point(0, y), .AutoSize = True,
                                .Font = New Font("Segoe UI Semibold", 10, FontStyle.Bold),
                                .ForeColor = Color.FromArgb(50, 50, 50)}
    End Function

    Private Function Resaltado(texto As String, x As Integer, y As Integer) As Label
        Return New Label With {.Text = texto, .Location = New Point(x, y), .Width = 640, .Height = 20, .AutoSize = False,
                                .Font = New Font("Segoe UI Semibold", 9),
                                .ForeColor = Color.FromArgb(50, 110, 70)}
    End Function

    ' =========================================================================
    '  Prellenado
    ' =========================================================================
    Private Sub PrellenarDesdeProyecto()
        _cargando = True
        Try
            Dim ps = _proyecto?.ParametrosSismicos
            Dim info = _proyecto?.Info
            If ps Is Nothing Then Return

            _cboZAS.SelectedItem = ps.ZAS
            _cboNDE.SelectedItem = ps.NDE
            If info IsNot Nothing Then
                _cboSE.SelectedItem = info.SistemaEstructural
                _cboSuelo.SelectedItem = info.TipoSuelo
                _cboGU.SelectedItem = info.GrupoUso
            End If

            _txtAa.Text = Num(ps.Aa)
            _txtAv.Text = Num(ps.Av)
            _txtFa.Text = Num(ps.Fa)
            _txtFv.Text = Num(ps.Fv)
            _txtR0.Text = Num(ps.R0)
            _txtPhiA.Text = NumODefault(ps.PhiA, 1)
            _txtPhiP.Text = NumODefault(ps.PhiP, 1)
            _txtPhiR.Text = NumODefault(ps.PhiR, 1)

            _txtH.Text = If(ps.H > 0, ps.H.ToString("0.##", Globalization.CultureInfo.InvariantCulture), "")
            _txtCt.Text = Num(ps.Ct)
            _txtAlpha.Text = Num(ps.Alpha)
            _txtCu.Text = Num(ps.Cu)
            _txtTelX.Text = Num(ps.T_el_X)
            _txtTelY.Text = Num(ps.T_el_Y)
            _txtTcrX.Text = Num(ps.T_cr_X)
            _txtTcrY.Text = Num(ps.T_cr_Y)
        Finally
            _cargando = False
        End Try
        If _txtH.Text = "" Then _txtH.Text = AlturaDelModelo().ToString("0.##", Globalization.CultureInfo.InvariantCulture)
        If _txtCt.Text = "" OrElse _txtAlpha.Text = "" Then SugerirCtAlpha()
        RefrescarI()
        RefrescarR()
        RefrescarTa()
        RefrescarTDiseno()
    End Sub

    Private Shared Function Num(v As Single) As String
        If v = 0 Then Return ""
        Return v.ToString("0.###", Globalization.CultureInfo.InvariantCulture)
    End Function

    Private Shared Function NumODefault(v As Single, def As Single) As String
        If v = 0 Then Return def.ToString("0.###", Globalization.CultureInfo.InvariantCulture)
        Return v.ToString("0.###", Globalization.CultureInfo.InvariantCulture)
    End Function

    Private Shared Function TryLeer(txt As TextBox) As Single
        Dim x As Double
        If MurosMacroService.LeerNumero(txt.Text, x) Then Return CSng(x)
        Return 0
    End Function

    Private Function AlturaDelModelo() As Single
        Dim muros = _proyecto?.Elementos?.Muros?.Lista_Muros
        If muros Is Nothing OrElse muros.Count = 0 Then Return 0
        Dim zMin = Double.MaxValue, zMax = Double.MinValue
        For Each m In muros
            If m?.Lista_Secciones Is Nothing Then Continue For
            For Each s In m.Lista_Secciones
                If s.Coor_Z_Bot < zMin Then zMin = s.Coor_Z_Bot
                If s.Coor_Z_Top > zMax Then zMax = s.Coor_Z_Top
            Next
        Next
        If zMin = Double.MaxValue OrElse zMax = Double.MinValue Then Return 0
        Return CSng(zMax - zMin)
    End Function

    ' =========================================================================
    '  Sugerencias NSR-10
    ' =========================================================================
    Private Sub SugerirCtAlpha()
        Select Case True
            Case Object.Equals(_cboSE.SelectedItem, eSistemaEstructural.Porticos)
                If String.IsNullOrWhiteSpace(_txtCt.Text) Then _txtCt.Text = "0.047"
                If String.IsNullOrWhiteSpace(_txtAlpha.Text) Then _txtAlpha.Text = "0.9"
            Case Object.Equals(_cboSE.SelectedItem, eSistemaEstructural.MCR), Object.Equals(_cboSE.SelectedItem, eSistemaEstructural.Combinado)
                If String.IsNullOrWhiteSpace(_txtCt.Text) Then _txtCt.Text = "0.049"
                If String.IsNullOrWhiteSpace(_txtAlpha.Text) Then _txtAlpha.Text = "0.75"
        End Select
    End Sub

    Private Sub SugerirCu()
        Dim av = TryLeer(_txtAv), fv = TryLeer(_txtFv)
        If av = 0 OrElse fv = 0 Then
            _lblEstado.Text = "Para sugerir Cu se necesitan Av y Fv."
            Return
        End If
        Dim cu = 1.75F - 1.2F * av * fv
        cu = Math.Max(1.2F, Math.Min(1.75F, cu))
        _txtCu.Text = cu.ToString("0.###", Globalization.CultureInfo.InvariantCulture)
    End Sub

    Private Sub RefrescarI()
        If _cboGU.SelectedItem Is Nothing Then
            _lblIDerivado.Text = ""
            Return
        End If
        Dim i = CoefIDe(CType(_cboGU.SelectedItem, eGrupoUso))
        _lblIDerivado.Text = String.Format(Globalization.CultureInfo.InvariantCulture,
                                           "→ I = {0:0.00}", i)
    End Sub

    Private Shared Function CoefIDe(g As eGrupoUso) As Single
        Select Case g
            Case eGrupoUso.IV : Return 1.5F
            Case eGrupoUso.III : Return 1.25F
            Case eGrupoUso.II : Return 1.1F
            Case Else : Return 1.0F
        End Select
    End Function

    Private Sub RefrescarR()
        Dim r0 = TryLeer(_txtR0)
        Dim pa = TryLeer(_txtPhiA) : If pa = 0 Then pa = 1
        Dim pp = TryLeer(_txtPhiP) : If pp = 0 Then pp = 1
        Dim pr = TryLeer(_txtPhiR) : If pr = 0 Then pr = 1
        If r0 = 0 Then
            _lblRDerivado.Text = "R = —  (falta R₀)"
        Else
            _lblRDerivado.Text = String.Format(Globalization.CultureInfo.InvariantCulture,
                                               "→ R = R₀·φa·φp·φr = {0:0.##}", r0 * pa * pp * pr)
        End If
    End Sub

    Private Sub RefrescarTa()
        Dim h = TryLeer(_txtH), ct = TryLeer(_txtCt), a = TryLeer(_txtAlpha), cu = TryLeer(_txtCu)
        If h <= 0 OrElse ct <= 0 OrElse a <= 0 Then
            _lblTa.Text = "Ta = — s   ·   Cu·Ta = — s"
        Else
            Dim ta = ct * Math.Pow(h, a)
            Dim cuta = If(cu > 0, cu * ta, ta)
            _lblTa.Text = String.Format(Globalization.CultureInfo.InvariantCulture,
                                        "→ Ta = {0:0.00} s   ·   Cu·Ta = {1:0.00} s", ta, cuta)
        End If
        RefrescarTDiseno()
    End Sub

    Private Sub RefrescarTDiseno()
        _lblTDisX.Text = "T diseño X = " & TDisenoTexto(TryLeer(_txtTcrX), TryLeer(_txtTelX))
        _lblTDisY.Text = "T diseño Y = " & TDisenoTexto(TryLeer(_txtTcrY), TryLeer(_txtTelY))
    End Sub

    Private Function TDisenoTexto(tcr As Single, tel As Single) As String
        Dim ta = TryLeer(_txtCu) * 0 ' solo para compilar la referencia
        Dim h = TryLeer(_txtH), ct = TryLeer(_txtCt), a = TryLeer(_txtAlpha), cu = TryLeer(_txtCu)
        Dim cuta As Single = 0
        If h > 0 AndAlso ct > 0 AndAlso a > 0 Then
            Dim tap = ct * Math.Pow(h, a)
            cuta = If(cu > 0, CSng(cu * tap), CSng(tap))
        End If
        Dim tAnal = If(tcr > 0, tcr, tel)
        If tAnal = 0 AndAlso cuta = 0 Then Return "— s"
        If tAnal = 0 Then Return String.Format(Globalization.CultureInfo.InvariantCulture, "{0:0.00} s  (= Cu·Ta)", cuta)
        If cuta = 0 Then Return String.Format(Globalization.CultureInfo.InvariantCulture, "{0:0.00} s  (= T analítico)", tAnal)
        Return String.Format(Globalization.CultureInfo.InvariantCulture,
                             "{0:0.00} s  (min entre T analítico {1:0.00} y Cu·Ta {2:0.00})",
                             Math.Min(tAnal, cuta), tAnal, cuta)
    End Function

    ' =========================================================================
    '  Guardar
    ' =========================================================================
    Private Sub Guardar_Click(sender As Object, e As EventArgs)
        If _proyecto?.ParametrosSismicos Is Nothing Then Return
        Dim ps = _proyecto.ParametrosSismicos
        If _cboZAS.SelectedItem IsNot Nothing Then ps.ZAS = CType(_cboZAS.SelectedItem, eAMZ)
        If _cboNDE.SelectedItem IsNot Nothing Then ps.NDE = CType(_cboNDE.SelectedItem, eDisipasion)
        If _proyecto.Info IsNot Nothing Then
            If _cboSE.SelectedItem IsNot Nothing Then _proyecto.Info.SistemaEstructural = CType(_cboSE.SelectedItem, eSistemaEstructural)
            If _cboSuelo.SelectedItem IsNot Nothing Then _proyecto.Info.TipoSuelo = CType(_cboSuelo.SelectedItem, eGrupoSuelo)
            If _cboGU.SelectedItem IsNot Nothing Then _proyecto.Info.GrupoUso = CType(_cboGU.SelectedItem, eGrupoUso)
        End If
        ps.Aa = TryLeer(_txtAa) : ps.Av = TryLeer(_txtAv)
        ps.Fa = TryLeer(_txtFa) : ps.Fv = TryLeer(_txtFv)
        ps.R0 = TryLeer(_txtR0)
        ps.PhiA = TryLeer(_txtPhiA) : ps.PhiP = TryLeer(_txtPhiP) : ps.PhiR = TryLeer(_txtPhiR)
        ps.CoefI = If(_cboGU.SelectedItem IsNot Nothing, CoefIDe(CType(_cboGU.SelectedItem, eGrupoUso)), 0)
        ps.H = TryLeer(_txtH)
        ps.Ct = TryLeer(_txtCt) : ps.Alpha = TryLeer(_txtAlpha) : ps.Cu = TryLeer(_txtCu)
        ps.T_el_X = TryLeer(_txtTelX) : ps.T_el_Y = TryLeer(_txtTelY)
        ps.T_cr_X = TryLeer(_txtTcrX) : ps.T_cr_Y = TryLeer(_txtTcrY)

        _lblEstado.Text = "Guardado."
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

    ' =========================================================================
    '  Importar desde plugin NSR-10 para ETABS (JSON)
    ' =========================================================================
    Private Sub ImportarJSON_Click(sender As Object, e As EventArgs)
        ' Refrescar los controles (Ta / CuTa / R / I se recalculan solos al tocar los campos).
        If PedirEImportar(Me, _proyecto) Then PrellenarDesdeProyecto()
    End Sub

    ''' <summary>Pide el JSON del plugin y lo vuelca en el proyecto. True si se importó. Lo usa también la pestaña
    ''' Derivas del Reporte Inicial de Muros.</summary>
    Public Shared Function PedirEImportar(owner As IWin32Window, proyecto As Proyecto) As Boolean
        If proyecto?.ParametrosSismicos Is Nothing Then Return False

        Using dlg As New OpenFileDialog() With {
            .Title = "Importar parámetros sísmicos desde ETABS",
            .Filter = "JSON NSR-10 (*.nsr10.arco.json)|*.nsr10.arco.json|Archivos JSON (*.json)|*.json",
            .CheckFileExists = True
        }
            If dlg.ShowDialog(owner) <> DialogResult.OK Then Return False

            Dim dto As ParametrosSismicosImportDTO
            Try
                dto = ParametrosSismicosImportService.Leer(dlg.FileName)
            Catch ex As Exception
                Logger.Error(ex, "Form_ParametrosSismicosEdificio.ImportarJSON", dlg.FileName)
                MessageBox.Show("No se pudo leer el archivo:" & Environment.NewLine & ex.Message,
                                 "Importación cancelada", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return False
            End Try

            Dim sobrescribir As Boolean = True
            If ParametrosSismicosImportService.TieneDatosPrevios(proyecto.ParametrosSismicos) Then
                Dim r = MessageBox.Show(
                    "Este proyecto ya tiene parámetros sísmicos cargados." & Environment.NewLine & Environment.NewLine &
                    "¿Desea sobrescribir TODOS los campos?" & Environment.NewLine &
                    "Sí = reemplaza todo con el archivo." & Environment.NewLine &
                    "No = llena solo los campos que estén vacíos.",
                    "Parámetros sísmicos existentes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
                Select Case r
                    Case DialogResult.Yes : sobrescribir = True
                    Case DialogResult.No : sobrescribir = False
                    Case Else : Return False   ' Cancel o cerrar
                End Select
            End If

            Dim n = ParametrosSismicosImportService.Aplicar(proyecto.ParametrosSismicos, proyecto.Info, dto, sobrescribir)
            Logger.Info("Form_ParametrosSismicosEdificio.ImportarJSON",
                         $"Fuente: {dlg.FileName} · schemaVersion={dto.SchemaVersion} · {n} campos aplicados · sobrescribirTodo={sobrescribir}")

            Dim origen = ParametrosSismicosImportService.DescribirOrigen(dto)
            Dim msg As String = $"Importados {n} campos desde {origen} (esquema v{dto.SchemaVersion})."
            If Not ParametrosSismicosImportService.EsVersion11(dto) Then
                msg &= Environment.NewLine & Environment.NewLine &
                        "JSON v1.0 — se cargaron solo los parámetros básicos." & Environment.NewLine &
                        "Para traer perfiles de deriva por modo, resúmenes y P-Δ, re-exporta desde el plugin NSR10Etabs ≥ v1.1."
            End If
            MessageBox.Show(msg, "Importación completada", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return True
        End Using
    End Function

End Class
