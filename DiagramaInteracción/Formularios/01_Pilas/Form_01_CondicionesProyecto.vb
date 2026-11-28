Imports System.Drawing
Imports System.Windows.Forms
Imports ARCO.eNumeradores

' ════════════════════════════════════════════════════════════════════════════
'  Form_01_CondicionesProyecto — condiciones del proyecto del módulo Pilas
'
'  Refuerzo transversal de las pilas (secciones circulares):
'    • Estribos cerrados → φc = 0.65, Pn,max = 0.80·P₀  (C.9.3.2.2 / C.10.3.6.2)
'    • Espiral           → φc = 0.75, Pn,max = 0.85·P₀  (C.9.3.2.2 / C.10.3.6.1)
'  OK guarda en cPilas.Transversal_Circular. Quien abre el diálogo recalcula
'  si Cambio = True.
' ════════════════════════════════════════════════════════════════════════════
Public Class Form_01_CondicionesProyecto
    Inherits Form

    Private ReadOnly _pilas As cPilas
    Private ReadOnly _rbEstribos As RadioButton
    Private ReadOnly _rbEspiral As RadioButton

    ''' <summary>True si el usuario cambió el tipo de refuerzo transversal.</summary>
    Public ReadOnly Property Cambio As Boolean
        Get
            Return _cambio
        End Get
    End Property
    Private _cambio As Boolean

    Public Sub New(pilas As cPilas)
        _pilas = pilas

        Me.Text = "Condiciones del proyecto — Pilas"
        Me.ClientSize = New Size(520, 330)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.BackColor = Color.White
        Me.Font = New Font("Segoe UI", 9.5F)

        Dim panelTop As New Panel() With {.Dock = DockStyle.Top, .Height = 42, .BackColor = Color.FromArgb(87, 87, 87)}
        panelTop.Controls.Add(New Label() With {
            .Text = "Condiciones del proyecto",
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 12, FontStyle.Bold),
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Padding = New Padding(14, 0, 0, 0)})

        Dim grp As New GroupBox() With {
            .Text = "Refuerzo transversal de las pilas",
            .Location = New Point(16, 58),
            .Size = New Size(488, 196)}

        _rbEstribos = New RadioButton() With {
            .Text = "Estribos cerrados",
            .Location = New Point(16, 28), .AutoSize = True,
            .Font = New Font("Segoe UI", 9.5F, FontStyle.Bold)}
        Dim lblEstribos As New Label() With {
            .Text = "φ = 0.65 en compresión · Pn,máx = 0.80·P₀ (NSR-10 C.9.3.2.2, C.10.3.6.2)",
            .Location = New Point(36, 52), .AutoSize = True, .ForeColor = Color.DimGray}

        _rbEspiral = New RadioButton() With {
            .Text = "Espiral",
            .Location = New Point(16, 84), .AutoSize = True,
            .Font = New Font("Segoe UI", 9.5F, FontStyle.Bold)}
        Dim lblEspiral As New Label() With {
            .Text = "φ = 0.75 en compresión · Pn,máx = 0.85·P₀ (NSR-10 C.9.3.2.2, C.10.3.6.1)",
            .Location = New Point(36, 108), .AutoSize = True, .ForeColor = Color.DimGray}

        Dim lblNota As New Label() With {
            .Text = "En tracción controlada φ = 0.90 en ambos casos; entre εy y 0.005 se interpola." & vbCrLf &
                    "Al aceptar se recalculan el diagrama y la flexo-compresión de todas las pilas.",
            .Location = New Point(16, 142), .Size = New Size(460, 44), .ForeColor = Color.FromArgb(87, 87, 87)}

        grp.Controls.AddRange({_rbEstribos, lblEstribos, _rbEspiral, lblEspiral, lblNota})

        Dim btnOK As New Button() With {.Text = "Aceptar", .Size = New Size(100, 32), .Location = New Point(296, 280),
                                        .BackColor = Color.FromArgb(87, 87, 87), .ForeColor = Color.White, .FlatStyle = FlatStyle.Flat}
        Dim btnCancel As New Button() With {.Text = "Cancelar", .Size = New Size(100, 32), .Location = New Point(404, 280),
                                            .DialogResult = DialogResult.Cancel, .FlatStyle = FlatStyle.Flat}
        AddHandler btnOK.Click, AddressOf Aceptar_Click

        Me.Controls.AddRange({grp, btnOK, btnCancel, panelTop})
        Me.AcceptButton = btnOK
        Me.CancelButton = btnCancel

        Dim espiral As Boolean = _pilas IsNot Nothing AndAlso _pilas.EsEspiral
        _rbEspiral.Checked = espiral
        _rbEstribos.Checked = Not espiral
    End Sub

    Private Sub Aceptar_Click(sender As Object, e As EventArgs)
        If _pilas IsNot Nothing Then
            Dim nuevo = If(_rbEspiral.Checked, eTransversalCircular.Espiral, eTransversalCircular.EstribosCerrados)
            _cambio = (nuevo <> _pilas.Transversal_Circular)
            _pilas.Transversal_Circular = nuevo
        End If
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

End Class
