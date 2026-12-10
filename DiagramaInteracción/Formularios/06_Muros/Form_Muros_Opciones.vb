Imports System.Drawing
Imports System.Windows.Forms
Imports ARCO.eNumeradores

' ════════════════════════════════════════════════════════════════════════════
'  Form_Muros_Opciones — parámetros de diseño del módulo Muros
'
'  Precarga desde proyecto.Elementos.Muros y proyecto.ParametrosSismicos.
'  OK persiste en cMuros.Opt_* y marca Opt_Validado_Usuario = True.
' ════════════════════════════════════════════════════════════════════════════
Public Class Form_Muros_Opciones
    Inherits Form

    ' Alias del proyecto global (patrón usado por los demás forms del módulo)
    Private ReadOnly proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto

    Private ReadOnly ColorEncabezado As Color = Color.FromArgb(87, 87, 87)
    Private ReadOnly ColorGrupo As Color = Color.FromArgb(235, 235, 235)

    ' Bloque 1 — Sísmico / norma
    Private _cbNDE As ComboBox
    Private _tbDuX As TextBox
    Private _tbDuY As TextBox
    Private _chkDuXYaAmplificado As CheckBox
    Private _chkDuYYaAmplificado As CheckBox
    Private _lblCombos As Label
    Private _btnCombosC As Button
    Private _lblCombosC As Label

    ' Bloque 2 — Método EB
    Private _rbMetodoDef As RadioButton
    Private _rbMetodoEsf As RadioButton
    Private _rbMetodoAmbos As RadioButton
    Private _chkLvDemanda As CheckBox
    Private _sinAviso As Boolean     ' True mientras el código (no el usuario) cambia los controles
    Private _rbChqSoloCrit As RadioButton
    Private _rbChqAuto As RadioButton
    Private _rbChqTodos As RadioButton
    Private _chkAplicarLwMu4Vu As CheckBox
    Private _chkDescontinuar015fc As CheckBox

    ' Bloque 3 — Valores de cálculo
    Private _tbFactorCLim As TextBox
    Private _rbFuenteARCO As RadioButton
    Private _rbFuenteETABS As RadioButton
    Private _tbFy As TextBox

    ' Bloque 4 — Condiciones del proyecto (en %)
    Private _tbAlrModerado As TextBox
    Private _tbAlrAlerta As TextBox
    Private _tbAlrLimite As TextBox
    Private _tbProtMinimo As TextBox
    Private _tbProtMaximo As TextBox
    Private _tbProtSalto As TextBox

    ' Botones
    Private _btnOK As Button
    Private _btnCancelar As Button
    Private _btnDefaults As Button

    Public Sub New()
        Me.Text = "Parámetros de diseño — Muros"
        Me.Size = New Size(720, 830)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.BackColor = Color.White
        Me.Font = New Font("Segoe UI", 9.5)

        ' ── Encabezado ────────────────────────────────────────────────────────
        Dim panelTop As New Panel() With {
            .Dock = DockStyle.Top,
            .Height = 42,
            .BackColor = ColorEncabezado
        }
        Dim lblTitulo As New Label() With {
            .Text = "Parámetros de diseño de muros estructurales",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 12, FontStyle.Bold),
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Padding = New Padding(14, 0, 0, 0)
        }
        panelTop.Controls.Add(lblTitulo)
        Me.Controls.Add(panelTop)

        ' ── Panel botones (abajo) ─────────────────────────────────────────────
        Dim panelBot As New Panel() With {
            .Dock = DockStyle.Bottom,
            .Height = 54,
            .BackColor = Color.FromArgb(250, 250, 250)
        }
        _btnOK = New Button() With {
            .Text = "OK",
            .Size = New Size(100, 32),
            .Location = New Point(500, 11),
            .BackColor = Color.FromArgb(21, 96, 130),
            .ForeColor = Color.White,
            .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold)
        }
        _btnCancelar = New Button() With {
            .Text = "Cancelar",
            .Size = New Size(100, 32),
            .Location = New Point(390, 11),
            .FlatStyle = FlatStyle.Flat
        }
        _btnDefaults = New Button() With {
            .Text = "Restaurar NSR-10",
            .Size = New Size(130, 32),
            .Location = New Point(14, 11),
            .FlatStyle = FlatStyle.Flat
        }
        AddHandler _btnOK.Click, AddressOf OnOK
        AddHandler _btnCancelar.Click, AddressOf OnCancelar
        AddHandler _btnDefaults.Click, AddressOf OnDefaults
        panelBot.Controls.Add(_btnOK)
        panelBot.Controls.Add(_btnCancelar)
        panelBot.Controls.Add(_btnDefaults)
        Me.Controls.Add(panelBot)

        ' ── Área scroll ───────────────────────────────────────────────────────
        Dim content As New Panel() With {
            .Dock = DockStyle.Fill,
            .AutoScroll = True,
            .BackColor = Color.White,
            .Padding = New Padding(14, 10, 14, 10)
        }

        Dim y As Integer = 10

        '─── Bloque 1 ─────────────────────────────────────────────────────────
        y = AgregarGrupo(content, y, "1. Sísmico / norma", 270, Sub(gb, yy)
                                                                     yy = AgregarLabel(gb, "Nivel de disipación (NDE):", 14, yy)
                                                                     _cbNDE = New ComboBox() With {
                                                                        .Location = New Point(260, yy - 24),
                                                                        .Width = 160,
                                                                        .DropDownStyle = ComboBoxStyle.DropDownList
                                                                     }
                                                                     _cbNDE.Items.AddRange({"DES", "DMO", "DMI"})
                                                                     gb.Controls.Add(_cbNDE)

                                                                     yy = AgregarLabel(gb, "δu en X (desplazamiento del techo, m):", 14, yy)
                                                                     _tbDuX = New TextBox() With {.Location = New Point(260, yy - 24), .Width = 100}
                                                                     _chkDuXYaAmplificado = New CheckBox() With {
                                                                        .Text = "δu ya amplificado por Cd/R",
                                                                        .Location = New Point(370, yy - 24),
                                                                        .AutoSize = True
                                                                     }
                                                                     gb.Controls.Add(_tbDuX)
                                                                     gb.Controls.Add(_chkDuXYaAmplificado)

                                                                     yy = AgregarLabel(gb, "δu en Y (desplazamiento del techo, m):", 14, yy)
                                                                     _tbDuY = New TextBox() With {.Location = New Point(260, yy - 24), .Width = 100}
                                                                     _chkDuYYaAmplificado = New CheckBox() With {
                                                                        .Text = "δu ya amplificado por Cd/R",
                                                                        .Location = New Point(370, yy - 24),
                                                                        .AutoSize = True
                                                                     }
                                                                     gb.Controls.Add(_tbDuY)
                                                                     gb.Controls.Add(_chkDuYYaAmplificado)

                                                                     yy = AgregarLabel(gb, "Combinaciones de diseño seleccionadas:", 14, yy)
                                                                     _lblCombos = New Label() With {
                                                                        .Location = New Point(260, yy - 24),
                                                                        .AutoSize = False,
                                                                        .Size = New Size(380, 44),
                                                                        .ForeColor = Color.FromArgb(80, 80, 80),
                                                                        .Font = New Font("Segoe UI", 9, FontStyle.Italic)
                                                                     }
                                                                     gb.Controls.Add(_lblCombos)

                                                                     yy += 22
                                                                     yy = AgregarLabel(gb, "Combinaciones para c (sismo X / Y):", 14, yy)
                                                                     _btnCombosC = New Button() With {
                                                                        .Text = "Revisar…",
                                                                        .Location = New Point(260, yy - 28),
                                                                        .Size = New Size(100, 28),
                                                                        .FlatStyle = FlatStyle.Flat,
                                                                        .Font = New Font("Segoe UI", 9)
                                                                     }
                                                                     AddHandler _btnCombosC.Click, AddressOf OnRevisarCombosC
                                                                     gb.Controls.Add(_btnCombosC)
                                                                     _lblCombosC = New Label() With {
                                                                        .Location = New Point(370, yy - 24),
                                                                        .AutoSize = True,
                                                                        .ForeColor = Color.FromArgb(80, 80, 80),
                                                                        .Font = New Font("Segoe UI", 9, FontStyle.Italic)
                                                                     }
                                                                     gb.Controls.Add(_lblCombosC)
                                                                 End Sub)

        '─── Bloque 2 ─────────────────────────────────────────────────────────
        y = AgregarGrupo(content, y, "2. Método de chequeo del elemento de borde", 312, Sub(gb, yy)
                                                                                             yy = AgregarLabel(gb, "Criterio de activación:", 14, yy)
                                                                                             ' Cada pregunta en su propio Panel: WinForms agrupa los RadioButton por contenedor, y con todos
                                                                                             ' en el GroupBox marcar la sección desmarcaba el criterio (se guardaba siempre "Ambos").
                                                                                             Dim pMetodo As New Panel() With {.Location = New Point(260, yy - 26), .Size = New Size(390, 94)}
                                                                                             gb.Controls.Add(pMetodo)
                                                                                             _rbMetodoDef = New RadioButton() With {.Text = "Deformaciones (NSR-10 C.21.9.6.2)", .Location = New Point(0, 2), .AutoSize = True}
                                                                                             _chkLvDemanda = New CheckBox() With {.Text = "Reportar LV req. por demanda, máx(Lw, Mu/4Vu)", .Location = New Point(20, 25), .AutoSize = True, .Enabled = False, .Font = New Font("Segoe UI", 9)}
                                                                                             _rbMetodoEsf = New RadioButton() With {.Text = "Esfuerzos (C.21.9.6.3)", .Location = New Point(0, 46), .AutoSize = True}
                                                                                             _rbMetodoAmbos = New RadioButton() With {.Text = "Ambos (envolvente, recomendado)", .Location = New Point(0, 68), .AutoSize = True}
                                                                                             pMetodo.Controls.AddRange({_rbMetodoDef, _chkLvDemanda, _rbMetodoEsf, _rbMetodoAmbos})
                                                                                             AddHandler _rbMetodoDef.CheckedChanged, AddressOf OnMetodoDefCambia
                                                                                             AddHandler _chkLvDemanda.CheckedChanged, AddressOf OnLvDemandaCambia
                                                                                             yy += 98

                                                                                             yy = AgregarLabel(gb, "Sección donde se evalúa c > c_lim:", 14, yy)
                                                                                             Dim pSeccion As New Panel() With {.Location = New Point(260, yy - 26), .Size = New Size(390, 72)}
                                                                                             gb.Controls.Add(pSeccion)
                                                                                             _rbChqSoloCrit = New RadioButton() With {.Text = "Solo sección crítica (base, norma pura)", .Location = New Point(0, 2), .AutoSize = True}
                                                                                             _rbChqAuto = New RadioButton() With {.Text = "Automática (sección con mayor Mu)", .Location = New Point(0, 24), .AutoSize = True}
                                                                                             _rbChqTodos = New RadioButton() With {.Text = "Todos los pisos (conservador)", .Location = New Point(0, 46), .AutoSize = True}
                                                                                             pSeccion.Controls.AddRange({_rbChqSoloCrit, _rbChqAuto, _rbChqTodos})
                                                                                             yy += 72

                                                                                             _chkAplicarLwMu4Vu = New CheckBox() With {
                                                                                                 .Text = "Aplicar mínimo prescriptivo LV ≥ max(Lw, Mu/(4·Vu))",
                                                                                                 .Location = New Point(14, yy - 24),
                                                                                                 .AutoSize = True
                                                                                             }
                                                                                             gb.Controls.Add(_chkAplicarLwMu4Vu)
                                                                                             yy += 24
                                                                                             _chkDescontinuar015fc = New CheckBox() With {
                                                                                                 .Text = "Descontinuar EB donde σ < 0.15·fc (solo método por esfuerzos)",
                                                                                                 .Location = New Point(14, yy - 24),
                                                                                                 .AutoSize = True
                                                                                             }
                                                                                             gb.Controls.Add(_chkDescontinuar015fc)
                                                                                         End Sub)

        '─── Bloque 3 ─────────────────────────────────────────────────────────
        y = AgregarGrupo(content, y, "3. Valores de cálculo", 160, Sub(gb, yy)
                                                                        yy = AgregarLabel(gb, "Factor φ aplicado a c_lim (default 0.9):", 14, yy)
                                                                        _tbFactorCLim = New TextBox() With {.Location = New Point(260, yy - 24), .Width = 80}
                                                                        gb.Controls.Add(_tbFactorCLim)

                                                                        yy = AgregarLabel(gb, "Fuente de c para el chequeo:", 14, yy)
                                                                        _rbFuenteARCO = New RadioButton() With {.Text = "ARCO (cálculo interno por combinación)", .Location = New Point(260, yy - 24), .AutoSize = True}
                                                                        gb.Controls.Add(_rbFuenteARCO)
                                                                        yy += 22
                                                                        _rbFuenteETABS = New RadioButton() With {.Text = "ETABS (C leído del Pier Summary)", .Location = New Point(260, yy - 24), .AutoSize = True}
                                                                        gb.Controls.Add(_rbFuenteETABS)
                                                                        yy += 26

                                                                        yy = AgregarLabel(gb, "fy para cálculos (MPa, default 420):", 14, yy)
                                                                        _tbFy = New TextBox() With {.Location = New Point(260, yy - 24), .Width = 80}
                                                                        gb.Controls.Add(_tbFy)
                                                                    End Sub)

        '─── Bloque 4 ─────────────────────────────────────────────────────────
        y = AgregarGrupo(content, y, "4. Condiciones del proyecto", 222, AddressOf LlenarCondiciones)

        content.Controls.Add(New Label() With {
            .Text = "Los valores se guardan en el proyecto (.esm) al presionar OK.",
            .Location = New Point(14, y + 6),
            .AutoSize = True,
            .ForeColor = Color.FromArgb(120, 120, 120),
            .Font = New Font("Segoe UI", 8.5, FontStyle.Italic)
        })

        Me.Controls.Add(content)
        content.BringToFront()

        AddHandler Me.Load, AddressOf FormOnLoad
    End Sub

    ''' <summary>Límites de ALR y criterio de protagónicos: criterios de la empresa, no de la norma, ajustables por proyecto.</summary>
    Private Sub LlenarCondiciones(gb As GroupBox, yy As Integer)
        Dim campo = Function(texto As String, unidad As String) As TextBox
                        yy = AgregarLabel(gb, texto, 14, yy)
                        Dim tb As New TextBox() With {.Location = New Point(340, yy - 26), .Width = 60, .TextAlign = HorizontalAlignment.Right}
                        gb.Controls.Add(tb)
                        gb.Controls.Add(New Label() With {.Text = unidad, .Location = New Point(406, yy - 24), .AutoSize = True,
                                                          .ForeColor = Color.FromArgb(80, 80, 80), .Font = New Font("Segoe UI", 9, FontStyle.Italic)})
                        yy += 2
                        Return tb
                    End Function
        _tbAlrModerado = campo("ALR moderado (referencia):", "% de f'c·Ag   (empresa: 20)")
        _tbAlrAlerta = campo("ALR de aviso en protagónicos:", "% de f'c·Ag   (empresa: 25)")
        _tbAlrLimite = campo("ALR límite (decide el veredicto):", "% de f'c·Ag   (empresa: 35)")
        yy += 8
        _tbProtMinimo = campo("Protagónicos: acumular al menos:", "% del cortante   (empresa: 40)")
        _tbProtMaximo = campo("Protagónicos: parar al llegar a:", "% del cortante   (empresa: 80)")
        _tbProtSalto = campo("Protagónicos: cortar en el salto de:", "% del muro anterior   (empresa: 75)")
    End Sub

    Private Sub MostrarCondiciones(alr As MurosFichaService.LimitesALR, crit As MurosMacroService.CriterioProtagonicos)
        _tbAlrModerado.Text = (alr.Moderado * 100).ToString("0.#")
        _tbAlrAlerta.Text = (alr.Alerta * 100).ToString("0.#")
        _tbAlrLimite.Text = (alr.Limite * 100).ToString("0.#")
        _tbProtMinimo.Text = (crit.Minimo * 100).ToString("0.#")
        _tbProtMaximo.Text = (crit.Maximo * 100).ToString("0.#")
        _tbProtSalto.Text = (crit.Salto * 100).ToString("0.#")
    End Sub

    ''' <summary>Lee el bloque 4. Nothing (con mensaje) si algún valor no tiene sentido.</summary>
    Private Function LeerCondiciones() As Single()
        Dim v(5) As Single
        Dim cajas = {_tbAlrModerado, _tbAlrAlerta, _tbAlrLimite, _tbProtMinimo, _tbProtMaximo, _tbProtSalto}
        Dim msg = ""
        For i = 0 To 5
            Dim x As Double
            If Not MurosMacroService.LeerNumero(cajas(i).Text, x) OrElse x <= 0 OrElse x > 100 Then
                msg = "Los valores de Condiciones del proyecto van en porcentaje, mayores que 0 y hasta 100."
                cajas(i).Focus()
                Exit For
            End If
            v(i) = CSng(x / 100)
        Next
        If msg = "" AndAlso Not (v(0) <= v(1) AndAlso v(1) <= v(2)) Then msg = "Los niveles de ALR deben ir en orden: moderado ≤ aviso ≤ límite."
        If msg = "" AndAlso v(3) > v(4) Then msg = "En protagónicos, el acumulado mínimo no puede superar el tope."
        If msg = "" Then Return v
        MessageBox.Show(Me, msg, "Condiciones del proyecto", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Return Nothing
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Helpers de layout
    ' ─────────────────────────────────────────────────────────────────────
    Private Function AgregarLabel(host As Control, texto As String, x As Integer, yy As Integer) As Integer
        host.Controls.Add(New Label() With {
            .Text = texto,
            .Location = New Point(x, yy),
            .AutoSize = True,
            .Font = New Font("Segoe UI", 9.5)
        })
        Return yy + 26
    End Function

    Private Function AgregarGrupo(host As Control, y As Integer, titulo As String, alto As Integer,
                                   relleno As Action(Of GroupBox, Integer)) As Integer
        Dim gb As New GroupBox() With {
            .Text = titulo,
            .Location = New Point(0, y),
            .Size = New Size(660, alto),
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .ForeColor = ColorEncabezado
        }
        relleno(gb, 32)
        host.Controls.Add(gb)
        Return y + alto + 10
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Carga/guarda
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub FormOnLoad(sender As Object, e As EventArgs)
        Dim muros = proyecto.Elementos.Muros
        If muros Is Nothing Then Return
        muros.AsegurarDefaultsOpciones()

        ' NDE viene del proyecto
        _cbNDE.SelectedItem = proyecto.ParametrosSismicos.NDE.ToString()

        _tbDuX.Text = muros.D_Techo_X.ToString("0.0000")
        _tbDuY.Text = muros.D_Techo_Y.ToString("0.0000")
        _chkDuXYaAmplificado.Checked = muros.Opt_DuX_YaAmplificado
        _chkDuYYaAmplificado.Checked = muros.Opt_DuY_YaAmplificado

        If muros.ListA_Combinaciones_Design Is Nothing OrElse muros.ListA_Combinaciones_Design.Count = 0 Then
            _lblCombos.Text = "(ninguna seleccionada — se usarán todas disponibles)"
        Else
            _lblCombos.Text = String.Join(", ", muros.ListA_Combinaciones_Design)
        End If
        ActualizarResumenCombosC()

        _sinAviso = True
        Select Case muros.Opt_Metodo_EB
            Case cMuros.eMetodoEB.Deformaciones : _rbMetodoDef.Checked = True
            Case cMuros.eMetodoEB.Esfuerzos : _rbMetodoEsf.Checked = True
            Case Else : _rbMetodoAmbos.Checked = True
        End Select
        _chkLvDemanda.Enabled = _rbMetodoDef.Checked
        _chkLvDemanda.Checked = muros.LvReportePorDemanda()
        _sinAviso = False

        Select Case muros.Opt_Chequeo_C
            Case cMuros.eChequeoC.AutomaticaEnvolvente : _rbChqAuto.Checked = True
            Case cMuros.eChequeoC.TodosPisos : _rbChqTodos.Checked = True
            Case Else : _rbChqSoloCrit.Checked = True
        End Select

        _chkAplicarLwMu4Vu.Checked = muros.Opt_Aplicar_LwMu4Vu
        _chkDescontinuar015fc.Checked = muros.Opt_Descontinuar_015fc
        _tbFactorCLim.Text = muros.Opt_Factor_CLim.ToString("0.00")

        If muros.Opt_Fuente_C_Chequeo = cMuros.eFuenteC.ETABS Then
            _rbFuenteETABS.Checked = True
        Else
            _rbFuenteARCO.Checked = True
        End If

        _tbFy.Text = muros.Opt_fy_Diseno.ToString("0")
        MostrarCondiciones(MurosFichaService.LimitesALR.De(muros), MurosMacroService.CriterioProtagonicos.De(muros))
    End Sub

    Private Sub OnOK(sender As Object, e As EventArgs)
        Try
            Dim muros = proyecto.Elementos.Muros
            Dim cond = LeerCondiciones()
            If cond Is Nothing Then Return

            ' NDE (sincroniza con ParametrosSismicos)
            Dim nde As eDisipasion
            If [Enum].TryParse(Of eDisipasion)(CStr(_cbNDE.SelectedItem), True, nde) Then
                proyecto.ParametrosSismicos.NDE = nde
            End If

            muros.D_Techo_X = ParseSingleSafe(_tbDuX.Text, muros.D_Techo_X)
            muros.D_Techo_Y = ParseSingleSafe(_tbDuY.Text, muros.D_Techo_Y)
            muros.Opt_DuX_YaAmplificado = _chkDuXYaAmplificado.Checked
            muros.Opt_DuY_YaAmplificado = _chkDuYYaAmplificado.Checked

            If _rbMetodoDef.Checked Then
                muros.Opt_Metodo_EB = cMuros.eMetodoEB.Deformaciones
            ElseIf _rbMetodoEsf.Checked Then
                muros.Opt_Metodo_EB = cMuros.eMetodoEB.Esfuerzos
            Else
                muros.Opt_Metodo_EB = cMuros.eMetodoEB.Ambos
            End If

            If _rbChqAuto.Checked Then
                muros.Opt_Chequeo_C = cMuros.eChequeoC.AutomaticaEnvolvente
            ElseIf _rbChqTodos.Checked Then
                muros.Opt_Chequeo_C = cMuros.eChequeoC.TodosPisos
            Else
                muros.Opt_Chequeo_C = cMuros.eChequeoC.SoloSeccionCritica
            End If

            muros.Opt_LV_Reporte_Demanda = _rbMetodoDef.Checked AndAlso _chkLvDemanda.Checked
            muros.Opt_Aplicar_LwMu4Vu = _chkAplicarLwMu4Vu.Checked
            muros.Opt_Descontinuar_015fc = _chkDescontinuar015fc.Checked
            muros.Opt_Factor_CLim = ParseSingleSafe(_tbFactorCLim.Text, 0.9F)

            muros.Opt_Fuente_C_Chequeo = If(_rbFuenteETABS.Checked, cMuros.eFuenteC.ETABS, cMuros.eFuenteC.ARCO)

            muros.Opt_fy_Diseno = ParseSingleSafe(_tbFy.Text, 420.0F)
            muros.Opt_Validado_Usuario = True

            muros.Opt_ALR_Moderado = cond(0)
            muros.Opt_ALR_Alerta = cond(1)
            muros.Opt_ALR_Limite = cond(2)
            If muros.Opt_Prot_Minimo <> cond(3) OrElse muros.Opt_Prot_Maximo <> cond(4) OrElse muros.Opt_Prot_Salto <> cond(5) Then
                muros.Opt_Prot_Minimo = cond(3)
                muros.Opt_Prot_Maximo = cond(4)
                muros.Opt_Prot_Salto = cond(5)
                If muros.Lista_Muros.Any(Function(m) m IsNot Nothing AndAlso m.Porc_Vs > 0) Then MurosMacroService.ActualizarProtagonicos(muros)
                Form_Muros_Protagonicos.NotificarCambio()
            End If

            Me.DialogResult = DialogResult.OK
            Me.Close()
        Catch ex As Exception
            MessageBox.Show("Error al guardar opciones: " & ex.Message, "Error",
                             MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  LV por demanda en todas las salidas (solo con el método por deformaciones)
    ' ─────────────────────────────────────────────────────────────────────

    ''' <summary>Aviso Sí/No antes de activar la opción. Reemplazable en las pruebas.</summary>
    Public ConfirmarLvDemanda As Func(Of Boolean) = AddressOf PreguntarLvDemanda

    Private Function PreguntarLvDemanda() As Boolean
        Return MessageBox.Show(Me,
            "ARCO reportará la longitud vertical (LV) requerida del elemento de borde POR DEMANDA:" & vbCrLf & vbCrLf &
            "      LV = máx(Lw, Mu / (4·Vu)),  en la base del muro" & vbCrLf & vbCrLf &
            "y NO como la suma de las alturas de los pisos donde se requiere, así que el valor puede ser menor. " &
            "Solo se reporta en los muros que requieren elemento de borde por deformaciones." & vbCrLf & vbCrLf &
            "Aplica a todo lo que sale del programa: tablas en pantalla, auditoría, Excel y reporte de revisión (.docx). " &
            "Si cambió el criterio de activación, vuelva a calcular los muros." & vbCrLf & vbCrLf &
            "¿Está de acuerdo en que el reporte se realice así?",
            "LV por demanda en los reportes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) = DialogResult.Yes
    End Function

    Private Sub OnMetodoDefCambia(sender As Object, e As EventArgs)
        _chkLvDemanda.Enabled = _rbMetodoDef.Checked
        If _sinAviso Then Return
        ' "No" deja el método por deformaciones con el LV de siempre (suma de pisos).
        FijarLvDemanda(_rbMetodoDef.Checked AndAlso ConfirmarLvDemanda())
    End Sub

    Private Sub OnLvDemandaCambia(sender As Object, e As EventArgs)
        If _sinAviso OrElse Not _chkLvDemanda.Checked Then Return
        If Not ConfirmarLvDemanda() Then FijarLvDemanda(False)
    End Sub

    Private Sub FijarLvDemanda(valor As Boolean)
        _sinAviso = True
        _chkLvDemanda.Checked = valor
        _sinAviso = False
    End Sub

    Private Sub ActualizarResumenCombosC()
        Dim muros = proyecto.Elementos.Muros
        If muros Is Nothing OrElse _lblCombosC Is Nothing Then Return
        Dim nX = muros.CombinacionesC(eDireccion.X).Count
        Dim nY = muros.CombinacionesC(eDireccion.Y).Count
        _lblCombosC.Text = $"X: {nX}   Y: {nY}   " &
                           If(muros.Combinaciones_C_Validadas, "(validadas)", "(propuesta automática)")
    End Sub

    Private Sub OnRevisarCombosC(sender As Object, e As EventArgs)
        Using dlg As New Form_Muros_CombinacionesC()
            dlg.ShowDialog(Me)
        End Using
        ActualizarResumenCombosC()
    End Sub

    Private Sub OnCancelar(sender As Object, e As EventArgs)
        Me.DialogResult = DialogResult.Cancel
        Me.Close()
    End Sub

    Private Sub OnDefaults(sender As Object, e As EventArgs)
        Dim muros = proyecto.Elementos.Muros
        muros.Opt_Validado_Usuario = False
        muros.AsegurarDefaultsOpciones()
        FormOnLoad(sender, e)
        MostrarCondiciones(New MurosFichaService.LimitesALR(), New MurosMacroService.CriterioProtagonicos())
    End Sub

    Private Function ParseSingleSafe(s As String, fallback As Single) As Single
        Dim v As Single
        If Single.TryParse(s, v) Then Return v
        Return fallback
    End Function

End Class
