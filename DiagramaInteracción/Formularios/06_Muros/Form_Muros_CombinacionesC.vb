Imports System.Drawing
Imports System.Windows.Forms
Imports ARCO.eNumeradores

' ════════════════════════════════════════════════════════════════════════════
'  Form_Muros_CombinacionesC — validar las combinaciones del c (C.21.9.6.2)
'
'  ARCO propone, a partir del nombre, qué combinaciones de diseño tienen sismo
'  principal en X (para los muros en X) y en Y (para los muros en Y). Aquí el
'  usuario las revisa y ajusta. Aceptar fija la selección
'  (cMuros.Combinaciones_C_Validadas = True); "Proponer" vuelve a la propuesta.
'
'  El criterio por esfuerzos NO depende de esta selección: usa todas las
'  combinaciones de diseño.
' ════════════════════════════════════════════════════════════════════════════
Public Class Form_Muros_CombinacionesC
    Inherits Form

    Private ReadOnly proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto

    Private ReadOnly ColorEncabezado As Color = Color.FromArgb(87, 87, 87)

    Private _lstX As CheckedListBox
    Private _lstY As CheckedListBox
    Private _lblX As Label
    Private _lblY As Label
    Private _lblAviso As Label

    Public Sub New()
        Me.Text = "Combinaciones para c — criterio por deformaciones"
        Me.Size = New Size(980, 640)
        Me.MinimumSize = New Size(760, 480)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MaximizeBox = True
        Me.MinimizeBox = False
        Me.BackColor = Color.White
        Me.Font = New Font("Segoe UI", 9.5)

        ' ── Encabezado ───────────────────────────────────────────────────
        Dim panelTop As New Panel() With {.Dock = DockStyle.Top, .Height = 92, .BackColor = Color.White}
        Dim lblTitulo As New Label() With {
            .Text = "Combinaciones para la profundidad del eje neutro c",
            .Dock = DockStyle.Top, .Height = 36,
            .BackColor = ColorEncabezado, .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 12, FontStyle.Bold),
            .TextAlign = ContentAlignment.MiddleLeft,
            .Padding = New Padding(14, 0, 0, 0)
        }
        Dim lblExpl As New Label() With {
            .Text = "NSR-10 C.21.9.6.2: c debe ser consistente con el desplazamiento de diseño δu. " &
                    "Los muros en X se revisan con las combinaciones de sismo X principal (1.0·Sx + 0.3·Sy) " &
                    "y los muros en Y con las de sismo Y principal. ARCO las propone por el nombre; " &
                    "revísalas y ajusta si hace falta. El criterio por esfuerzos usa todas las combinaciones de diseño.",
            .Dock = DockStyle.Fill,
            .ForeColor = Color.FromArgb(70, 70, 70),
            .Padding = New Padding(14, 6, 14, 0)
        }
        panelTop.Controls.Add(lblExpl)
        panelTop.Controls.Add(lblTitulo)

        ' ── Botones ──────────────────────────────────────────────────────
        Dim panelBot As New Panel() With {.Dock = DockStyle.Bottom, .Height = 54, .BackColor = Color.FromArgb(250, 250, 250)}
        Dim btnOK As New Button() With {
            .Text = "Aceptar", .Size = New Size(110, 32),
            .Anchor = AnchorStyles.Right Or AnchorStyles.Top,
            .BackColor = Color.FromArgb(87, 87, 87), .ForeColor = Color.White,
            .FlatStyle = FlatStyle.Flat, .Font = New Font("Segoe UI", 10, FontStyle.Bold)
        }
        Dim btnCancel As New Button() With {
            .Text = "Cancelar", .Size = New Size(100, 32),
            .Anchor = AnchorStyles.Right Or AnchorStyles.Top, .FlatStyle = FlatStyle.Flat
        }
        Dim btnProponer As New Button() With {
            .Text = "Proponer automáticamente", .Size = New Size(190, 32),
            .Location = New Point(14, 11), .FlatStyle = FlatStyle.Flat
        }
        _lblAviso = New Label() With {
            .Location = New Point(214, 18), .AutoSize = True,
            .ForeColor = Color.FromArgb(150, 90, 0),
            .Font = New Font("Segoe UI", 9, FontStyle.Italic)
        }
        AddHandler panelBot.Resize, Sub()
                                        btnOK.Location = New Point(panelBot.Width - 124, 11)
                                        btnCancel.Location = New Point(panelBot.Width - 234, 11)
                                    End Sub
        AddHandler btnOK.Click, AddressOf OnAceptar
        AddHandler btnCancel.Click, Sub()
                                        Me.DialogResult = DialogResult.Cancel
                                        Me.Close()
                                    End Sub
        AddHandler btnProponer.Click, Sub() CargarListas(proponer:=True)
        panelBot.Controls.AddRange({btnOK, btnCancel, btnProponer, _lblAviso})
        Me.AcceptButton = btnOK
        Me.CancelButton = btnCancel

        ' ── Dos columnas ─────────────────────────────────────────────────
        Dim tabla As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill, .ColumnCount = 2, .RowCount = 1,
            .Padding = New Padding(10, 6, 10, 6)
        }
        tabla.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        tabla.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        tabla.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        tabla.Controls.Add(CrearColumna("Muros en X — sismo X principal", _lstX, _lblX), 0, 0)
        tabla.Controls.Add(CrearColumna("Muros en Y — sismo Y principal", _lstY, _lblY), 1, 0)

        Me.Controls.Add(tabla)
        Me.Controls.Add(panelBot)
        Me.Controls.Add(panelTop)
        tabla.BringToFront()

        AddHandler Me.Load, Sub() CargarListas(proponer:=False)
    End Sub

    Private Function CrearColumna(titulo As String, ByRef lista As CheckedListBox, ByRef lblConteo As Label) As Control
        Dim gb As New GroupBox() With {
            .Text = titulo, .Dock = DockStyle.Fill,
            .Font = New Font("Segoe UI", 10, FontStyle.Bold), .ForeColor = ColorEncabezado,
            .Padding = New Padding(8)
        }
        lista = New CheckedListBox() With {
            .Dock = DockStyle.Fill, .CheckOnClick = True, .IntegralHeight = False,
            .Font = New Font("Segoe UI", 9.5), .ForeColor = Color.Black,
            .BorderStyle = BorderStyle.FixedSingle
        }
        lblConteo = New Label() With {
            .Dock = DockStyle.Bottom, .Height = 24,
            .Font = New Font("Segoe UI", 9, FontStyle.Italic), .ForeColor = Color.FromArgb(90, 90, 90),
            .TextAlign = ContentAlignment.MiddleLeft
        }
        Dim lblRef = lblConteo
        Dim lstRef = lista
        AddHandler lista.ItemCheck, Sub(s, e)
                                        ' ItemCheck corre ANTES de aplicar el cambio.
                                        Dim n = lstRef.CheckedItems.Count + If(e.NewValue = CheckState.Checked, 1, -1)
                                        lblRef.Text = $"{n} de {lstRef.Items.Count} seleccionadas"
                                    End Sub
        gb.Controls.Add(lista)
        gb.Controls.Add(lblConteo)
        Return gb
    End Function

    Private Sub CargarListas(proponer As Boolean)
        Dim muros = proyecto.Elementos.Muros
        If muros Is Nothing Then Return
        Dim diseno = If(muros.ListA_Combinaciones_Design, New List(Of String)())

        Dim selX As List(Of String)
        Dim selY As List(Of String)
        If proponer Then
            selX = MuroCombinacionesCService.ProponerCombinacionesC(diseno, eDireccion.X)
            selY = MuroCombinacionesCService.ProponerCombinacionesC(diseno, eDireccion.Y)
        Else
            selX = muros.CombinacionesC(eDireccion.X)
            selY = muros.CombinacionesC(eDireccion.Y)
        End If

        Llenar(_lstX, _lblX, diseno, selX)
        Llenar(_lstY, _lblY, diseno, selY)

        If diseno.Count = 0 Then
            _lblAviso.Text = "No hay combinaciones de diseño seleccionadas."
        ElseIf selX.Count = 0 OrElse selY.Count = 0 Then
            _lblAviso.Text = "No se reconoció sismo en alguna dirección por el nombre: selecciónalas a mano."
        ElseIf proponer OrElse Not muros.Combinaciones_C_Validadas Then
            _lblAviso.Text = "Propuesta automática (sin validar)."
        Else
            _lblAviso.Text = ""
        End If
    End Sub

    Private Shared Sub Llenar(lst As CheckedListBox, lbl As Label, todas As List(Of String), sel As List(Of String))
        Dim setSel As New HashSet(Of String)(sel)
        lst.BeginUpdate()
        lst.Items.Clear()
        For Each c In todas
            lst.Items.Add(c, setSel.Contains(c))
        Next
        lst.EndUpdate()
        lbl.Text = $"{lst.CheckedItems.Count} de {lst.Items.Count} seleccionadas"
    End Sub

    Private Sub OnAceptar(sender As Object, e As EventArgs)
        Try
            Dim muros = proyecto.Elementos.Muros
            If _lstX.CheckedItems.Count = 0 OrElse _lstY.CheckedItems.Count = 0 Then
                Dim r = MessageBox.Show(
                    "Hay una dirección sin combinaciones. Los muros de esa dirección no tendrán c de ARCO " &
                    "para el criterio por deformaciones (se usará el de ETABS si existe)." & vbCrLf & vbCrLf &
                    "¿Guardar de todas formas?",
                    "Combinaciones para c", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                If r <> DialogResult.Yes Then Return
            End If
            muros.Lista_Combinaciones_C_X = _lstX.CheckedItems.Cast(Of Object)().Select(Function(o) o.ToString()).ToList()
            muros.Lista_Combinaciones_C_Y = _lstY.CheckedItems.Cast(Of Object)().Select(Function(o) o.ToString()).ToList()
            muros.Combinaciones_C_Validadas = True
            Logger.Info("Form_Muros_CombinacionesC",
                        $"Combinaciones para c validadas: X={muros.Lista_Combinaciones_C_X.Count}, Y={muros.Lista_Combinaciones_C_Y.Count}")
            Me.DialogResult = DialogResult.OK
            Me.Close()
        Catch ex As Exception
            Logger.Error(ex, "Form_Muros_CombinacionesC.OnAceptar")
            MessageBox.Show("Error al guardar: " & ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

End Class
