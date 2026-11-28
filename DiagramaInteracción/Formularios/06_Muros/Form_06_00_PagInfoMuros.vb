Imports ARCO.eNumeradores
Imports ARCO.Funciones_00_Varias
Imports ARCO.MuroService
Imports ARCO.SeccionMuro

Public Class Form_06_00_PagInfoMuros
    Public Shared proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto

    Dim nuevaFuente As System.Drawing.Font = New System.Drawing.Font("Microsoft Sans Serif", 10, FontStyle.Bold)

    Private Sub Combo_Elementos_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Combo_Elementos.SelectedIndexChanged
        Try
            Tabla_Info_Seccion.Rows.Clear()
            Tabla_Info_EBorde.Rows.Clear()

            Dim Elemento As String = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Name
            Dim Seccion = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Lista_Secciones

            Dim SeccionesPatron As List(Of SeccionMuro)

            If IsNothing(Seccion.FindAll(Function(p) p.S_Patron = True)) Then
            Else
                SeccionesPatron = Seccion.FindAll(Function(p) p.S_Patron = True)

                For j = 0 To SeccionesPatron.Count - 1
                    C_Similar_1.Items.Add(SeccionesPatron(j).Piso)
                    C_Similar.Items.Add(SeccionesPatron(j).Piso)
                Next
            End If

            For i = 0 To (Seccion.Count * 2 - 1)
                Tabla_Info_Seccion.Rows.Add()
                Tabla_Info_EBorde.Rows.Add()
            Next

            Tabla_Info_Seccion.Refresh()
            Tabla_Info_EBorde.Refresh()

            For i = 0 To ((Seccion.Count * 2) - 1) Step 2

                Tabla_Info_Seccion.Rows(i).Cells(0).Value = Seccion(i / 2).Piso
                Tabla_Info_Seccion.Rows(i).Cells(1).Value = Seccion(i / 2).fc
                Tabla_Info_Seccion.Rows(i).Cells(2).Value = Seccion(i / 2).tw_Planos
                Tabla_Info_Seccion.Rows(i).Cells(3).Value = Seccion(i / 2).Lw_Planos
                Tabla_Info_Seccion.Rows(i).Cells(4).Value = "Top"
                Tabla_Info_Seccion.Rows(i + 1).Cells(4).Value = "Bottom"

                If Seccion(i / 2).S_Patron = False Then
                    Tabla_Info_Seccion.Rows(i).Cells(5).Value = "None"
                    Tabla_Info_Seccion.Rows(i + 1).Cells(5).Value = "None"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Patron).Value = "None"
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.Patron).Value = "None"
                Else
                    Tabla_Info_Seccion.Rows(i).Cells(5).Value = "Si"
                    Tabla_Info_Seccion.Rows(i + 1).Cells(5).Value = "Si"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Patron).Value = "Si"
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.Patron).Value = "Si"
                End If

                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Piso).Value = Seccion(i / 2).Piso
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Fc).Value = Seccion(i / 2).fc
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Tw).Value = Seccion(i / 2).tw_Planos
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Lw).Value = Seccion(i / 2).Lw_Planos
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Estacion).Value = "Top"
                Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.Estacion).Value = "Bottom"

                If proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Ref_Modificado_Muros = False Then
                    For j = 7 To 14

                        Tabla_Info_Seccion.Rows(i).Cells(j).Value = 0
                        Tabla_Info_Seccion.Rows(i + 1).Cells(j).Value = 0

                        Tabla_Info_EBorde.Rows(i).Cells(j + 1).Value = 0
                        Tabla_Info_EBorde.Rows(i + 1).Cells(j + 1).Value = 0

                        Tabla_Info_EBorde.Rows(i).Cells(j + 15).Value = 0
                        Tabla_Info_EBorde.Rows(i + 1).Cells(j + 15).Value = 0

                    Next

                    Tabla_Info_Seccion.Rows(i).Cells(5).Value = "None"
                    Tabla_Info_Seccion.Rows(i).Cells(6).Value = ""
                    Tabla_Info_Seccion.Rows(i).Cells(18).Value = 0

                    Tabla_Info_Seccion.Rows(i).Cells(15).Value = "None"
                    Tabla_Info_Seccion.Rows(i).Cells(16).Value = "0"
                    Tabla_Info_Seccion.Rows(i).Cells(17).Value = "None"
                    Tabla_Info_Seccion.Rows(i).Cells(19).Value = "0"

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Patron).Value = "None"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Similar).Value = ""
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Lh).Value = 0

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Ramas).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_AsEq).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Tipo).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B10).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_BarraRamas).Value = 0

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_BarraRamas).Value = "#2"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Tipo).Value = "None"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_BarraRamas).Value = "#2"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Tipo).Value = "None"

                Else

                    Tabla_Info_Seccion.Rows(i).Cells(7).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_2
                    Tabla_Info_Seccion.Rows(i).Cells(8).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_3
                    Tabla_Info_Seccion.Rows(i).Cells(9).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_4
                    Tabla_Info_Seccion.Rows(i).Cells(10).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_5
                    Tabla_Info_Seccion.Rows(i).Cells(11).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_6
                    Tabla_Info_Seccion.Rows(i).Cells(12).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_7
                    Tabla_Info_Seccion.Rows(i).Cells(13).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_8
                    Tabla_Info_Seccion.Rows(i).Cells(14).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_10

                    Tabla_Info_Seccion.Rows(i + 1).Cells(7).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_2
                    Tabla_Info_Seccion.Rows(i + 1).Cells(8).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_3
                    Tabla_Info_Seccion.Rows(i + 1).Cells(9).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_4
                    Tabla_Info_Seccion.Rows(i + 1).Cells(10).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_5
                    Tabla_Info_Seccion.Rows(i + 1).Cells(11).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_6
                    Tabla_Info_Seccion.Rows(i + 1).Cells(12).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_7
                    Tabla_Info_Seccion.Rows(i + 1).Cells(13).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_8
                    Tabla_Info_Seccion.Rows(i + 1).Cells(14).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_10

                    Tabla_Info_Seccion.Rows(i).Cells(15).Value = Seccion(i / 2).Malla.Malla
                    Tabla_Info_Seccion.Rows(i).Cells(16).Value = Convert.ToString(Seccion(i / 2).Malla.Capas)
                    Tabla_Info_Seccion.Rows(i).Cells(17).Value = Seccion(i / 2).RefH_W_Col.Acero
                    Tabla_Info_Seccion.Rows(i).Cells(18).Value = Seccion(i / 2).RefH_W_Col.Separacion
                    Tabla_Info_Seccion.Rows(i).Cells(19).Value = Convert.ToString(Seccion(i / 2).RefH_W_Col.Capas)

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Lh).Value = Seccion(i / 2).EB_I_Top.L_EB
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B2).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B3).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B4).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B5).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B6).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B7).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B8).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B10).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B2).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B3).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B4).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B5).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B6).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B7).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B8).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B10).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Ramas).Value = Convert.ToString(Seccion(i / 2).EB_I_Top.RefH.Capas)
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_BarraRamas).Value = Seccion(i / 2).EB_I_Top.RefH.Acero
                    If Seccion(i / 2).EB_I_Top.RefH.Acero = "User" Then
                        Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_AsEq).Value = Seccion(i / 2).EB_I_Top.RefH.Acero_T / Seccion(i / 2).EB_I_Top.RefH.Capas
                    End If

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Sep).Value = Seccion(i / 2).EB_I_Top.RefH.Separacion

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Lh).Value = Seccion(i / 2).EB_D_Top.L_EB

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B2).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B3).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B4).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B5).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B6).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B7).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B8).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B10).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B2).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B3).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B4).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B5).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B6).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B7).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B8).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B10).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Ramas).Value = Convert.ToString(Seccion(i / 2).EB_D_Top.RefH.Capas)
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_BarraRamas).Value = Seccion(i / 2).EB_D_Top.RefH.Acero
                    If Seccion(i / 2).EB_D_Top.RefH.Acero = "User" Then
                        Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_AsEq).Value = Seccion(i / 2).EB_D_Top.RefH.Acero_T / Seccion(i / 2).EB_D_Top.RefH.Capas
                    End If
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Sep).Value = Seccion(i / 2).EB_D_Top.RefH.Separacion

                    ' Mostrar "Similar A" guardada
                    Dim simVal As String = If(String.IsNullOrEmpty(Seccion(i / 2).S_Similar), "", Seccion(i / 2).S_Similar)
                    Tabla_Info_Seccion.Rows(i).Cells(6).Value = simVal
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Similar).Value = simVal

                End If
            Next

        Catch ex As Exception
            Logger.Error(ex, "Form_06_00_PagInfoMuros.Combo_Elementos_SelectedIndexChanged",
                         "Error al cargar secciones del muro: " & Combo_Elementos.Text)
        Finally
            T_Seccion.Text = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Label
        End Try

    End Sub

    Private Sub Tabla_Info_Seccion_CellContentClick(sender As Object, e As DataGridViewCellEventArgs) Handles Tabla_Info_Seccion.CellValueChanged
        For i = 0 To Tabla_Info_Seccion.Rows.Count - 1
            For j = 7 To 14
                If Tabla_Info_Seccion.Rows(i).Cells(j).Value <> 0 Then
                    Color_Celda(Tabla_Info_Seccion, i, j)
                End If
            Next
        Next
    End Sub
    Private Sub Tabla_Info_Eb_CellContentClick(sender As Object, e As DataGridViewCellEventArgs) Handles Tabla_Info_EBorde.CellValueChanged
        For i = 0 To Tabla_Info_EBorde.Rows.Count - 1
            For j = ColEB.I_B2 To ColEB.I_B10
                If Tabla_Info_EBorde.Rows(i).Cells(j).Value <> 0 Then
                    Color_Celda(Tabla_Info_EBorde, i, j)
                End If
            Next
            For j = ColEB.D_B2 To ColEB.D_B10
                If Tabla_Info_EBorde.Rows(i).Cells(j).Value <> 0 Then
                    Color_Celda(Tabla_Info_EBorde, i, j)
                End If
            Next
        Next
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Columnas de Tabla_Info_EBorde. UNA definición para guardar (Button4_Click) y
    '  mostrar (SelectedIndexChanged): antes eran números sueltos (7–19 / 21–33) y el
    '  bucle que pinta las barras de D recorría 21–28 (Long. EBD sí, #10 no).
    '  VerificarColumnasEB compara con los encabezados del Designer al abrir.
    ' ─────────────────────────────────────────────────────────────────────
    Public NotInheritable Class ColEB
        Private Sub New()
        End Sub
        Public Const Piso As Integer = 0
        Public Const Fc As Integer = 1
        Public Const Tw As Integer = 2
        Public Const Lw As Integer = 3
        Public Const Estacion As Integer = 4
        Public Const Patron As Integer = 5
        Public Const Similar As Integer = 6
        Public Const I_Lh As Integer = 7
        Public Const I_B2 As Integer = 8
        Public Const I_B3 As Integer = 9
        Public Const I_B4 As Integer = 10
        Public Const I_B5 As Integer = 11
        Public Const I_B6 As Integer = 12
        Public Const I_B7 As Integer = 13
        Public Const I_B8 As Integer = 14
        Public Const I_B10 As Integer = 15
        Public Const I_Ramas As Integer = 16
        Public Const I_BarraRamas As Integer = 17
        Public Const I_AsEq As Integer = 18
        Public Const I_Sep As Integer = 19
        Public Const I_Tipo As Integer = 20
        Public Const D_Lh As Integer = 21
        Public Const D_B2 As Integer = 22
        Public Const D_B3 As Integer = 23
        Public Const D_B4 As Integer = 24
        Public Const D_B5 As Integer = 25
        Public Const D_B6 As Integer = 26
        Public Const D_B7 As Integer = 27
        Public Const D_B8 As Integer = 28
        Public Const D_B10 As Integer = 29
        Public Const D_Ramas As Integer = 30
        Public Const D_BarraRamas As Integer = 31
        Public Const D_AsEq As Integer = 32
        Public Const D_Sep As Integer = 33
        Public Const D_Tipo As Integer = 34
        Public Const Total As Integer = 35
    End Class

    ''' <summary>Nothing si la grilla coincide con ColEB; si no, la descripción de la primera diferencia.</summary>
    Public Shared Function VerificarColumnasEB(dgv As DataGridView) As String
        If dgv Is Nothing Then Return "sin grilla"
        If dgv.Columns.Count <> ColEB.Total Then Return $"la grilla tiene {dgv.Columns.Count} columnas; se esperaban {ColEB.Total}"
        Dim esperado As New Dictionary(Of Integer, String) From {
            {ColEB.Piso, "Piso"}, {ColEB.I_Lh, "Long. EBI"}, {ColEB.D_Lh, "Long. EBD"},
            {ColEB.I_B2, "#2"}, {ColEB.I_B10, "#10"}, {ColEB.D_B2, "#2"}, {ColEB.D_B10, "#10"},
            {ColEB.I_Ramas, "Ramas"}, {ColEB.D_Ramas, "Ramas"}, {ColEB.I_AsEq, "As Equi"}, {ColEB.D_AsEq, "As Equi"},
            {ColEB.I_Sep, "Sep."}, {ColEB.D_Sep, "Sep."}, {ColEB.I_Tipo, "Tipo Elemento"}, {ColEB.D_Tipo, "Tipo Elemento"}}
        For Each kv In esperado
            Dim h = If(dgv.Columns(kv.Key).HeaderText, "")
            If h.IndexOf(kv.Value, StringComparison.OrdinalIgnoreCase) < 0 Then
                Return $"columna {kv.Key}: encabezado '{h}', se esperaba '{kv.Value}'"
            End If
        Next
        Return Nothing
    End Function

    Sub Color_Celda(ByVal Tabla As DataGridView, ByVal Fila As Integer, ByVal Columna As Integer)
        Tabla.Rows(Fila).Cells(Columna).Style.BackColor = Color.FromArgb(198, 224, 180)
        Tabla.Rows(Fila).Cells(Columna).Style.ForeColor = Color.Red
    End Sub


    Private Sub Form_06_00_PagInfoMuros_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim dif = VerificarColumnasEB(Tabla_Info_EBorde)
        If dif IsNot Nothing Then Logger.Warning("Form_06_00_PagInfoMuros", "Tabla_Info_EBorde no coincide con ColEB: " & dif)
        ' Ajusta la ventana al monitor y habilita scroll vertical: la maqueta
        ' de este formulario tiene Y y altos fijos y no cabe en pantallas bajas.
        PilaVerticalAdaptable.AjustarAPantallaConScroll(Me)

        Dim Tabla = Tabla_Info_Seccion
        For i = 0 To Tabla.ColumnCount - 1
            If i < 5 Then
                If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                    Tabla.Columns(i).ReadOnly = True
                    Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                    Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
                End If
            End If
        Next


        Tabla = Tabla_Info_EBorde
        For i = 0 To Tabla.ColumnCount - 1
            If i < 5 Then
                If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                    Tabla.Columns(i).ReadOnly = True
                    Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                    Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
                End If
            End If
        Next

        If proyecto.Elementos.Muros.Lista_Muros.Count > 0 Then
            For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                Combo_Elementos.Items.Add(proyecto.Elementos.Muros.Lista_Muros(i).Name)
            Next
            Combo_Elementos.Text = proyecto.Elementos.Muros.Lista_Muros(0).Name
        End If

        ' ── Menú: Diagrama de Interacción ────────────────────────────────────
        Dim menuDI As New ToolStripMenuItem("Diagrama de Interacción P-M")
        menuDI.ForeColor = Color.White
        menuDI.BackColor = Color.FromArgb(87, 87, 87)
        AddHandler menuDI.Click, AddressOf AbrirDiagramaInteraccion
        OpcionesToolStripMenuItem.DropDownItems.Add(menuDI)

        ' ── Menú: Sección Transversal ─────────────────────────────────────────
        Dim menuSec As New ToolStripMenuItem("Ver Sección Transversal")
        menuSec.ForeColor = Color.White
        menuSec.BackColor = Color.FromArgb(87, 87, 87)
        AddHandler menuSec.Click, AddressOf AbrirSeccionTransversal
        OpcionesToolStripMenuItem.DropDownItems.Add(menuSec)

        ' ── Menú contextual: llenar columna ──────────────────────────────────
        ConfigurarMenuLlenarColumna()

        ' ── Botón "EB Simétrico": copia refuerzo del EB izquierdo al derecho ──
        ' Ancho 140 (menor que CALCULAR = 173) centrado contra CALCULAR, cuyo
        ' centro X es 35 + 173/2 = 121.5 → X = 121.5 - 70 ≈ 52.
        Dim btnEBSim As New Button() With {
            .Text = "EB SIMÉTRICO" & vbCrLf & "Copiar I → D",
            .BackColor = Color.FromArgb(87, 87, 87),
            .ForeColor = Color.White,
            .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Microsoft Sans Serif", 9, FontStyle.Bold),
            .Location = New Point(52, 433),
            .Size = New Size(140, 50),
            .UseVisualStyleBackColor = False,
            .TextAlign = ContentAlignment.MiddleCenter
        }
        AddHandler btnEBSim.Click, AddressOf BtnEBSimetrico_Click
        Panel4.Controls.Add(btnEBSim)

    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  EB Simétrico: para TODAS las filas del muro seleccionado, copia las
    '  13 columnas del EB izquierdo (7-19) a las del derecho (21-33). La fila
    '  par (Top) trae L_EB y RefH, la impar (Bot) solo barras — ambas se
    '  copian en el mismo barrido, offset constante +14.
    '
    '  Acción puntual, no persistente: el usuario puede seguir editando
    '  Der después si necesita asimetría puntual.
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub BtnEBSimetrico_Click(sender As Object, e As EventArgs)
        If Tabla_Info_EBorde.Rows.Count = 0 Then
            MessageBox.Show("Primero seleccione un muro con secciones.", "EB Simétrico",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim resp = MessageBox.Show(
            "Se copiará el refuerzo del EB izquierdo al EB derecho en todas las filas del muro seleccionado." & vbCrLf & vbCrLf &
            "Los valores actuales del EB derecho se sobrescribirán. ¿Continuar?",
            "EB Simétrico — Copiar Izq → Der",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question)
        If resp <> DialogResult.Yes Then Return

        Try
            For Each row As DataGridViewRow In Tabla_Info_EBorde.Rows
                For j As Integer = ColEB.I_Lh To ColEB.I_Sep
                    row.Cells(j + (ColEB.D_Lh - ColEB.I_Lh)).Value = row.Cells(j).Value
                Next
            Next
            ' Mantener la convención visual: celdas > 0 pintadas con Color_Celda.
            Tabla_Info_Eb_CellContentClick(sender, New DataGridViewCellEventArgs(0, 0))
        Catch ex As Exception
            Logger.Error(ex, "Form_06_00_PagInfoMuros.BtnEBSimetrico_Click",
                         "Copia simétrica de EB_I a EB_D")
            MessageBox.Show("Error al aplicar simetría: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub AbrirDiagramaInteraccion(sender As Object, e As EventArgs)
        Dim muro = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text)
        If muro Is Nothing OrElse muro.Lista_Secciones.Count = 0 Then
            MessageBox.Show("Seleccione un muro con secciones calculadas.", "Sin datos",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim sec = muro.Lista_Secciones(0)
        If sec.Lista_Mn_Top Is Nothing OrElse sec.Lista_Mn_Top.Count = 0 Then
            MessageBox.Show("Primero aplique el refuerzo (Botón 'Guardar') para calcular el diagrama de interacción.",
                            "Sin diagrama", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim form As New Form_DiagramaInteraccionMuro() With {
            .Muro = muro,
            .Seccion = sec,
            .NombreMuro = muro.Label,
            .NombrePiso = sec.Piso,
            .ListaCombinacionesDesign = proyecto.Elementos.Muros.ListA_Combinaciones_Design,
            .Combinaciones = sec.Lista_Combinaciones
        }
        form.Show(Me)
    End Sub

    Private Sub AbrirSeccionTransversal(sender As Object, e As EventArgs)
        Dim muro = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text)
        If muro Is Nothing OrElse muro.Lista_Secciones.Count = 0 Then
            MessageBox.Show("Seleccione un muro con secciones.", "Sin datos",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim sec = muro.Lista_Secciones(0)
        Dim form As New Form_SeccionMuroViewer() With {
            .Seccion = sec,
            .NombreMuro = muro.Label,
            .NombrePiso = sec.Piso
        }
        form.Show(Me)
    End Sub

    Private Sub Button4_Click(sender As Object, e As EventArgs) Handles Button4.Click
        'Try

        Dim Seccion = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Lista_Secciones
        Dim Elemento As String = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Name

        proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Label = T_Seccion.Text

        ' Pre-lectura: guardar S_Patron y S_Similar para todas las secciones
        For k = 0 To (Seccion.Count - 1) * 2 Step 2
            Seccion(k / 2).S_Patron = (If(Tabla_Info_Seccion.Rows(k).Cells(5).Value?.ToString(), "") = "Si")
            Seccion(k / 2).S_Similar = If(Tabla_Info_Seccion.Rows(k).Cells(6).Value?.ToString(), "").Trim()
        Next

        For i = 0 To (Seccion.Count - 1) * 2 Step 2
            Seccion(i / 2).fc = Convert.ToSingle(Tabla_Info_Seccion.Rows(i).Cells(1).Value)
            Seccion(i / 2).tw_Planos = Convert.ToSingle(Tabla_Info_Seccion.Rows(i).Cells(2).Value)
            Seccion(i / 2).Lw_Planos = Convert.ToSingle(Tabla_Info_Seccion.Rows(i).Cells(3).Value)
            Seccion(i / 2).AgM = Seccion(i / 2).Lw_Planos * Seccion(i / 2).tw_Planos

            ' Si es "Similar a" otra sección, saltarla — se procesa en la segunda pasada
            If Not String.IsNullOrEmpty(Seccion(i / 2).S_Similar) Then Continue For

            '============== REFUERZO LONGITUDINAL =====================

            Dim AsT_Top As Single = 0
            Dim AsT_Bot As Single = 0

            Dim Count_Barras_Top As Integer = 0
            Dim Count_Barras_Bot As Integer = 0

            Dim currentIndex As Integer = i

            ' Usar un array para las propiedades de refuerzo de muro
            Dim topBarras() As Action(Of Integer) = {
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_2 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_3 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_4 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_5 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_6 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_7 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_8 = c,
                Nothing, ' Para #9, no se usa
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Top.Barras_10 = c
            }

            Dim bottomBarras() As Action(Of Integer) = {
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_2 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_3 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_4 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_5 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_6 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_7 = c,
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_8 = c,
                Nothing, ' Para #9, no se usa
                Sub(c) Seccion(currentIndex / 2).Refuerzo_Muro_Bottom.Barras_10 = c
            }

            Dim Count_Barras As Integer = 1


            If Seccion(i / 2).Refuerzo_Muro_Top_Pr.Barras.Count > 0 Then

                Seccion(i / 2).Refuerzo_Muro_Top_Pr.Barras.Clear()

            End If

            If Seccion(i / 2).Refuerzo_Muro_Bot_Pr.Barras.Count > 0 Then

                Seccion(i / 2).Refuerzo_Muro_Bot_Pr.Barras.Clear()

            End If

            For j As Integer = 2 To 10 ' Asumiendo que las barras están desde #2 hasta #10
                If j <> 9 Then
                    Dim columnIndex As Integer = 7 + (j - 2)
                    If j = 10 Then
                        columnIndex = 7 + (j - 3)
                    End If

                    Dim CantidadBarra_Top As Integer = Convert.ToInt16(Tabla_Info_Seccion.Rows(i).Cells(columnIndex).Value)
                    Dim CantidadBarra_Bot As Integer = Convert.ToInt16(Tabla_Info_Seccion.Rows(i + 1).Cells(columnIndex).Value)

                    ' Asignar la cantidad a la propiedad correspondiente
                    topBarras(j - 2)?.Invoke(CantidadBarra_Top)
                    bottomBarras(j - 2)?.Invoke(CantidadBarra_Bot)

                    Dim barra As String = "#" & j.ToString()
                    Dim As_Barra As Single = BarraData.BarraAreas(barra)
                    Dim Db_Barra As Single = BarraData.BarraDb(barra)

                    If BarraData.BarraAreas.ContainsKey(barra) Then
                        AsT_Top += As_Barra * CantidadBarra_Top
                        AsT_Bot += As_Barra * CantidadBarra_Bot
                    End If

                    Count_Barras_Top += CantidadBarra_Top
                    Count_Barras_Bot += CantidadBarra_Bot

                    If CantidadBarra_Top > 0 Then
                        Dim barraInfoTop As New BarraInfo With {
                            .Id = Count_Barras,
                            .Id_Barra = j,
                            .String_Barra = barra,
                            .Count_Barras = CantidadBarra_Top,
                            .Ast = As_Barra * CantidadBarra_Top,
                            .Db = Db_Barra
                        }

                        Seccion(i / 2).Refuerzo_Muro_Top_Pr.Barras.Add(barraInfoTop)
                        Count_Barras += 1

                    End If

                    If CantidadBarra_Bot > 0 Then
                        Dim barraInfoBottom As New BarraInfo With {
                            .Id = Count_Barras,
                            .Id_Barra = j,
                            .String_Barra = barra,
                            .Count_Barras = CantidadBarra_Bot,
                            .Ast = As_Barra * CantidadBarra_Bot,
                            .Db = Db_Barra
                        }

                        Seccion(i / 2).Refuerzo_Muro_Bot_Pr.Barras.Add(barraInfoBottom)
                        Count_Barras += 1

                    End If

                End If
            Next

            Seccion(i / 2).Cantidad_Barras_Col_Bot = Count_Barras_Bot
            Seccion(i / 2).Cantidad_Barras_Col_Top = Count_Barras_Top

            Dim mallaString As String = If(Tabla_Info_Seccion.Rows(i).Cells(15).Value?.ToString(), "None")
            Dim mallaTipo As MallaTipo = StringToMallaTipo(mallaString)

            ' La malla se lee de la tabla ANTES de sumarla al acero vertical. Antes se usaba
            ' Malla.Capas guardado (0 en el primer guardado, o el valor anterior si se cambiaba),
            ' y la malla no entraba en la cuantía longitudinal.
            Seccion(i / 2).Malla.Tipo_Malla = mallaTipo
            Seccion(i / 2).Malla.Malla = mallaString
            Seccion(i / 2).Malla.Capas = Convert.ToInt16(Tabla_Info_Seccion.Rows(i).Cells(16).Value)
            Seccion(i / 2).Malla.Acero_T = AceroMallas(mallaTipo) * Seccion(i / 2).Malla.Capas

            ' AceroMallas está en mm²/m por capa → × Lw [m] = mm² de malla vertical en la sección
            Dim As_Malla_Vertical As Single = Seccion(i / 2).Malla.Acero_T * Seccion(i / 2).Lw_Planos
            Seccion(i / 2).AsT_Top_Col = AsT_Top + As_Malla_Vertical
            Seccion(i / 2).AsT_Bot_Col = AsT_Bot + As_Malla_Vertical
            Seccion(i / 2).Cuantia_Top_Col = (Seccion(i / 2).AsT_Top_Col / (Seccion(i / 2).AgM * 1000000)) * 100
            Seccion(i / 2).Cuantia_Bot_Col = (Seccion(i / 2).AsT_Bot_Col / (Seccion(i / 2).AgM * 1000000)) * 100

            Seccion(i / 2).RefH_W_Col.Acero = Tabla_Info_Seccion.Rows(i).Cells(17).Value
            Seccion(i / 2).RefH_W_Col.Separacion = Convert.ToSingle(Tabla_Info_Seccion.Rows(i).Cells(18).Value)
            Seccion(i / 2).RefH_W_Col.Capas = Convert.ToInt16(Tabla_Info_Seccion.Rows(i).Cells(19).Value)
            If Seccion(i / 2).RefH_W_Col.Separacion > 0 Then
                Seccion(i / 2).RefH_W_Col.Acero_T = (1 / Seccion(i / 2).RefH_W_Col.Separacion + 1) * AreaRefuerzo(Seccion(i / 2).RefH_W_Col.Acero) * Seccion(i / 2).RefH_W_Col.Capas
            End If
            Seccion(i / 2).Rho_H_col = CalculoCuantia(Seccion(i / 2).tw_Planos, Seccion(i / 2).Malla.Malla, Seccion(i / 2).Malla.Capas, 1, Seccion(i / 2).RefH_W_Col.Acero, Seccion(i / 2).RefH_W_Col.Capas, Seccion(i / 2).RefH_W_Col.Separacion)
            'Seccion(i / 2).AsH_Col = Seccion(i / 2).Malla.Acero_T + Seccion(i / 2).RefH_W_Col.Acero_T
            Seccion(i / 2).AsH_Col = Seccion(i / 2).Rho_H_col * 1000 * Seccion(i / 2).tw_Planos * 1000

            ' ------------- Tabla Elementos de Borde ----------------------
            '--------- INFORMACION DE EB IZQUIERDO ---------------
            Seccion(i / 2).EB_I_Top.L_EB = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Lh).Value)
            Seccion(i / 2).EB_I_Bot.L_EB = Seccion(i / 2).EB_I_Top.L_EB

            Seccion(i / 2).EB_I_Top.Barras_L.Barras_2 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B2).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_3 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B3).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_4 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B4).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_5 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B5).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_6 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B6).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_7 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B7).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_8 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B8).Value
            Seccion(i / 2).EB_I_Top.Barras_L.Barras_10 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B10).Value

            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_2 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B2).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_3 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B3).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_4 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B4).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_5 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B5).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_6 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B6).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_7 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B7).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_8 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B8).Value
            Seccion(i / 2).EB_I_Bot.Barras_L.Barras_10 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B10).Value

            AsT_Top = 0
            AsT_Bot = 0

            For j As Integer = 2 To 10
                If j <> 9 Then
                    Dim columnIndex As Integer = 8 + (j - 2)
                    If j = 10 Then
                        columnIndex = 8 + (j - 3)
                    End If

                    Dim barra As String = "#" & j.ToString()
                    Dim ac As Single = 0
                    If BarraData.BarraAreas.ContainsKey(barra) Then
                        ac = BarraData.BarraAreas(barra)
                    End If

                    Dim numBar_Top As Single = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(columnIndex).Value)
                    Dim numBar_Bot As Single = Convert.ToSingle(Tabla_Info_EBorde.Rows(i + 1).Cells(columnIndex).Value)
                    AsT_Top += ac * numBar_Top
                    AsT_Bot += ac * numBar_Bot
                End If
            Next

            Seccion(i / 2).EB_I_Top.Cuantia_L = (AsT_Top / (Seccion(i / 2).EB_I_Top.L_EB * Seccion(i / 2).tw_Planos * 1000000)) * 100

            Seccion(i / 2).EB_I_Top.RefH.Capas = Convert.ToInt16(Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Ramas).Value)
            Seccion(i / 2).EB_I_Top.RefH.Acero = Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_BarraRamas).Value

            Dim area_ref_var As Single = 0
            If Seccion(i / 2).EB_I_Top.RefH.Acero = "User" Then
                area_ref_var = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_AsEq).Value)
            Else
                area_ref_var = AreaRefuerzo(Seccion(i / 2).EB_I_Top.RefH.Acero)
            End If

            Seccion(i / 2).EB_I_Top.RefH.Acero_T = area_ref_var * Seccion(i / 2).EB_I_Top.RefH.Capas

            Seccion(i / 2).EB_I_Top.RefH.Separacion = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Sep).Value)

            If Seccion(i / 2).EB_I_Top.Cuantia_L > (2.8 / 420) Then
                Seccion(i / 2).EB_I_Top.Tipo_EB_Req = "No especial"
                Seccion(i / 2).Req_EB_I_Top_NoEsp = True
            Else
                Seccion(i / 2).Req_EB_I_Top_NoEsp = False
            End If

            Seccion(i / 2).EB_I_Bot.RefH.Capas = Seccion(i / 2).EB_I_Top.RefH.Capas
            Seccion(i / 2).EB_I_Bot.RefH.Acero = Seccion(i / 2).EB_I_Top.RefH.Acero
            Seccion(i / 2).EB_I_Bot.RefH.Separacion = Seccion(i / 2).EB_I_Top.RefH.Separacion
            Seccion(i / 2).EB_I_Bot.RefH.Acero_T = Seccion(i / 2).EB_I_Top.RefH.Acero_T
            Seccion(i / 2).EB_I_Bot.Cuantia_L = (AsT_Bot / (Seccion(i / 2).EB_I_Bot.L_EB * Seccion(i / 2).tw_Planos * 1000000)) * 100
            If Seccion(i / 2).EB_I_Bot.Cuantia_L > (2.8 / 420) Then
                Seccion(i / 2).EB_I_Bot.Tipo_EB_Req = "No especial"
                Seccion(i / 2).Req_EB_I_Bot_NoEsp = True
            Else
                Seccion(i / 2).Req_EB_I_Bot_NoEsp = False
            End If

            '--------- INFORMACION DE EB DERECHO ---------------
            Seccion(i / 2).EB_D_Top.L_EB = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Lh).Value)
            Seccion(i / 2).EB_D_Bot.L_EB = Seccion(i / 2).EB_D_Top.L_EB

            Seccion(i / 2).EB_D_Top.Barras_L.Barras_2 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B2).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_3 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B3).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_4 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B4).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_5 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B5).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_6 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B6).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_7 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B7).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_8 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B8).Value
            Seccion(i / 2).EB_D_Top.Barras_L.Barras_10 = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B10).Value

            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_2 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B2).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_3 = Tabla_Info_EBorde.Rows(i + +1).Cells(ColEB.D_B3).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_4 = Tabla_Info_EBorde.Rows(i + +1).Cells(ColEB.D_B4).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_5 = Tabla_Info_EBorde.Rows(i + +1).Cells(ColEB.D_B5).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_6 = Tabla_Info_EBorde.Rows(i + +1).Cells(ColEB.D_B6).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_7 = Tabla_Info_EBorde.Rows(i + +1).Cells(ColEB.D_B7).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_8 = Tabla_Info_EBorde.Rows(i + +1).Cells(ColEB.D_B8).Value
            Seccion(i / 2).EB_D_Bot.Barras_L.Barras_10 = Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B10).Value

            AsT_Top = 0
            AsT_Bot = 0

            For j As Integer = 2 To 10
                If j <> 9 Then
                    Dim columnIndex As Integer = 22 + (j - 2)
                    If j = 10 Then
                        columnIndex = 22 + (j - 3)
                    End If

                    Dim barra As String = "#" & j.ToString()
                    Dim ac As Single = 0
                    If BarraData.BarraAreas.ContainsKey(barra) Then
                        ac = BarraData.BarraAreas(barra)
                    End If

                    Dim numBar_Top As Single = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(columnIndex).Value)
                    Dim numBar_Bot As Single = Convert.ToSingle(Tabla_Info_EBorde.Rows(i + 1).Cells(columnIndex).Value)
                    AsT_Top += ac * numBar_Top
                    AsT_Bot += ac * numBar_Bot
                End If
            Next

            Seccion(i / 2).EB_D_Top.RefH.Capas = Convert.ToInt16(Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Ramas).Value)
            Seccion(i / 2).EB_D_Top.RefH.Acero = Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_BarraRamas).Value


            If Seccion(i / 2).EB_D_Top.RefH.Acero = "User" Then
                area_ref_var = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_AsEq).Value)
            Else
                area_ref_var = AreaRefuerzo(Seccion(i / 2).EB_D_Top.RefH.Acero)
            End If

            Seccion(i / 2).EB_D_Top.RefH.Acero_T = area_ref_var * Seccion(i / 2).EB_D_Top.RefH.Capas
            Seccion(i / 2).EB_D_Top.RefH.Separacion = Convert.ToSingle(Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Sep).Value)

            Seccion(i / 2).EB_D_Top.Cuantia_L = (AsT_Top / (Seccion(i / 2).EB_D_Top.L_EB * Seccion(i / 2).tw_Planos * 1000000)) * 100

            If Seccion(i / 2).EB_D_Top.Cuantia_L > (2.8 / 420) Then
                Seccion(i / 2).EB_D_Top.Tipo_EB_Req = "No especial"
                Seccion(i / 2).Req_EB_D_Top_NoEsp = True
            Else
                Seccion(i / 2).Req_EB_D_Top_NoEsp = False
            End If

            Seccion(i / 2).EB_D_Bot.RefH.Capas = Seccion(i / 2).EB_D_Top.RefH.Capas
            Seccion(i / 2).EB_D_Bot.RefH.Acero = Seccion(i / 2).EB_D_Top.RefH.Acero
            Seccion(i / 2).EB_D_Bot.RefH.Separacion = Seccion(i / 2).EB_D_Top.RefH.Separacion
            Seccion(i / 2).EB_D_Bot.RefH.Acero_T = Seccion(i / 2).EB_D_Top.RefH.Acero_T
            Seccion(i / 2).EB_D_Bot.Cuantia_L = (AsT_Bot / (Seccion(i / 2).EB_D_Bot.L_EB * Seccion(i / 2).tw_Planos * 1000000)) * 100

            If Seccion(i / 2).EB_D_Bot.Cuantia_L > (2.8 / 420) Then
                Seccion(i / 2).EB_D_Bot.Tipo_EB_Req = "No especial"
                Seccion(i / 2).Req_EB_D_Bot_NoEsp = True
            Else
                Seccion(i / 2).Req_EB_D_Bot_NoEsp = False
            End If

            'Analisis de la ubicación y tipo de refuerzo
            ' Capas de las barras verticales (ver MuroService.CapasVerticales).
            Dim Num_Capas As Integer = MuroService.CapasVerticales(Seccion(i / 2).RefH_W_Col.Capas, Seccion(i / 2).Malla.Capas,
                                                                   Math.Max(Seccion(i / 2).Cantidad_Barras_Col_Top, Seccion(i / 2).Cantidad_Barras_Col_Bot))
            For Each pr In {Seccion(i / 2).Refuerzo_Muro_Top_Pr, Seccion(i / 2).Refuerzo_Muro_Bot_Pr}
                For Each bi As BarraInfo In pr.Barras
                    If Num_Capas > 1 AndAlso bi.Count_Barras Mod Num_Capas <> 0 Then
                        Logger.Warning("Form_06_00_PagInfoMuros.Refuerzo",
                                       $"{Seccion(i / 2).Name} {Seccion(i / 2).Piso}: {bi.Count_Barras} {bi.String_Barra} no se reparten en {Num_Capas} capas; " &
                                       $"al diagrama entran {bi.Count_Barras \ Num_Capas * Num_Capas}.")
                    End If
                Next
            Next
            Dim B As Single = Seccion(i / 2).tw_Planos
            Dim H As Single = Seccion(i / 2).Lw_Planos

            Seccion(i / 2).Refuerzo_Muro_Top_Pr.OrdenarBarrasPorId()
            Seccion(i / 2).Refuerzo_Muro_Bot_Pr.OrdenarBarrasPorId()

            ' -------------- UBICACIÓN DE REFUERZO TOP --------------

            Dim Num_Lineas As Integer = If(Num_Capas > 0, Seccion(i / 2).Cantidad_Barras_Col_Top \ Num_Capas, 0)

            If Seccion(i / 2).ListaRefuerzoCompleto_Top.Count > 0 Then
                Seccion(i / 2).ListaRefuerzoCompleto_Top.Clear()
            End If

            If Num_Lineas > 0 AndAlso Seccion(i / 2).Refuerzo_Muro_Top_Pr.Barras.Count > 0 Then

                ' Orden de asignación exterior→interior: [0, N-1, 1, N-2, 2, ...]
                Dim Assign_Top As New List(Of Integer)
                Dim lo_t As Integer = 0, hi_t As Integer = Num_Lineas - 1
                While lo_t <= hi_t
                    If lo_t = hi_t Then
                        Assign_Top.Add(lo_t)
                    Else
                        Assign_Top.Add(lo_t)
                        Assign_Top.Add(hi_t)
                    End If
                    lo_t += 1 : hi_t -= 1
                End While

                ' Espaciado basado en la primera barra (la mayor)
                Dim Db_ref_t As Single = Seccion(i / 2).Refuerzo_Muro_Top_Pr.Barras(0).Db / 1000
                Dim S_t As Single = If(Num_Lineas > 1, (H - 0.04 - Db_ref_t) / (Num_Lineas - 1), 0)

                Dim fillIdx_t As Integer = 0

                For Each Barra As BarraInfo In Seccion(i / 2).Refuerzo_Muro_Top_Pr.Barras
                    Dim Db_m As Single = Barra.Db / 1000
                    Dim As_b As Single = BarraData.BarraAreas(Barra.String_Barra)
                    Dim Y_Bot_b As Single = -H / 2 + 0.02 + Db_m / 2
                    Dim Coor_X_1 As Single = -B / 2 + 0.02 + Db_m / 2
                    Dim Coor_X_2 As Single = B / 2 - 0.02 - Db_m / 2

                    Dim N_pos As Integer = Barra.Count_Barras \ Num_Capas

                    For k = 0 To N_pos - 1
                        Dim posIdx As Integer = Assign_Top(fillIdx_t + k)
                        Dim Coor_Y As Single = Y_Bot_b + posIdx * S_t

                        If Num_Capas = 2 Then
                            Seccion(i / 2).ListaRefuerzoCompleto_Top.Add(New RefuerzoSimple(Barra.Id, Barra.String_Barra, Barra.Db, As_b, Coor_X_1, Coor_Y))
                            Seccion(i / 2).ListaRefuerzoCompleto_Top.Add(New RefuerzoSimple(Barra.Id, Barra.String_Barra, Barra.Db, As_b, Coor_X_2, Coor_Y))
                        Else
                            Seccion(i / 2).ListaRefuerzoCompleto_Top.Add(New RefuerzoSimple(Barra.Id, Barra.String_Barra, Barra.Db, As_b, 0, Coor_Y))
                        End If
                    Next

                    fillIdx_t += N_pos
                Next

            End If

            ' -------------- UBICACIÓN DE REFUERZO BOT --------------

            Num_Lineas = If(Num_Capas > 0, Seccion(i / 2).Cantidad_Barras_Col_Bot \ Num_Capas, 0)

            If Seccion(i / 2).ListaRefuerzoCompleto_Bot.Count > 0 Then
                Seccion(i / 2).ListaRefuerzoCompleto_Bot.Clear()
            End If

            If Num_Lineas > 0 AndAlso Seccion(i / 2).Refuerzo_Muro_Bot_Pr.Barras.Count > 0 Then

                Dim Assign_Bot As New List(Of Integer)
                Dim lo_b As Integer = 0, hi_b As Integer = Num_Lineas - 1
                While lo_b <= hi_b
                    If lo_b = hi_b Then
                        Assign_Bot.Add(lo_b)
                    Else
                        Assign_Bot.Add(lo_b)
                        Assign_Bot.Add(hi_b)
                    End If
                    lo_b += 1 : hi_b -= 1
                End While

                Dim Db_ref_b As Single = Seccion(i / 2).Refuerzo_Muro_Bot_Pr.Barras(0).Db / 1000
                Dim S_b As Single = If(Num_Lineas > 1, (H - 0.04 - Db_ref_b) / (Num_Lineas - 1), 0)

                Dim fillIdx_b As Integer = 0

                For Each Barra As BarraInfo In Seccion(i / 2).Refuerzo_Muro_Bot_Pr.Barras
                    Dim Db_m As Single = Barra.Db / 1000
                    Dim As_b As Single = BarraData.BarraAreas(Barra.String_Barra)
                    Dim Y_Bot_b As Single = -H / 2 + 0.02 + Db_m / 2
                    Dim Coor_X_1 As Single = -B / 2 + 0.02 + Db_m / 2
                    Dim Coor_X_2 As Single = B / 2 - 0.02 - Db_m / 2

                    Dim N_pos As Integer = Barra.Count_Barras \ Num_Capas

                    For k = 0 To N_pos - 1
                        Dim posIdx As Integer = Assign_Bot(fillIdx_b + k)
                        Dim Coor_Y As Single = Y_Bot_b + posIdx * S_b

                        If Num_Capas = 2 Then
                            Seccion(i / 2).ListaRefuerzoCompleto_Bot.Add(New RefuerzoSimple(Barra.Id, Barra.String_Barra, Barra.Db, As_b, Coor_X_1, Coor_Y))
                            Seccion(i / 2).ListaRefuerzoCompleto_Bot.Add(New RefuerzoSimple(Barra.Id, Barra.String_Barra, Barra.Db, As_b, Coor_X_2, Coor_Y))
                        Else
                            Seccion(i / 2).ListaRefuerzoCompleto_Bot.Add(New RefuerzoSimple(Barra.Id, Barra.String_Barra, Barra.Db, As_b, 0, Coor_Y))
                        End If
                    Next

                    fillIdx_b += N_pos
                Next

            End If

            '====== DIAGRAMA DE INTERACCIÓN + C/D (MuroService, único punto) =======
            MuroService.ActualizarDiagramaYFactor(Seccion(i / 2), proyecto.Elementos.Muros.ListA_Combinaciones_Design)

        Next

        ' Segunda pasada: procesar secciones "Similar a" copiando datos del patrón
        For i = 0 To (Seccion.Count - 1) * 2 Step 2
            Dim simPiso As String = Seccion(i / 2).S_Similar
            If String.IsNullOrEmpty(simPiso) Then Continue For

            Dim patronSec = Seccion.Find(Function(s) s.Piso = simPiso AndAlso s.S_Patron)
            If patronSec Is Nothing Then Continue For

            CopiarRefuerzoDesdePatron(Seccion(i / 2), patronSec)

            MuroService.ActualizarDiagramaYFactor(Seccion(i / 2), proyecto.Elementos.Muros.ListA_Combinaciones_Design)
        Next

        ' Calcular verificaciones (cortante, C_Limite, EB) para el muro actual
        Dim muroActual = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Elemento)
        If muroActual IsNot Nothing Then VerificarMuro(muroActual)

        muroActual.Ref_Modificado_Muros = True

        If proyecto.Elementos.Muros.Lista_Muros.FindIndex(Function(p) p.Name = Elemento) < Combo_Elementos.Items.Count - 1 Then

            Combo_Elementos.Text = proyecto.Elementos.Muros.Lista_Muros(proyecto.Elementos.Muros.Lista_Muros.FindIndex(Function(p) p.Name = Elemento) + 1).Name

        Else

            MessageBox.Show("Hecho.", "Información Ingresada", MessageBoxButtons.OK, MessageBoxIcon.Information)

        End If

        'Catch ex As Exception

        'End Try

    End Sub

    ' Wrapper público para que otros formularios (p. ej. Form_06_PagMuros tras
    ' recargar Pier Forces) puedan re-ejecutar la verificación sin depender de
    ' Button4 ni del combo seleccionado en pantalla.
    Public Sub VerificarMuro_Publico(Elemento As Muro)
        VerificarMuro(Elemento)
    End Sub

    ' Verifica cortante, C_Limite y elementos de borde para UN muro.
    ' Es llamado automáticamente por Button4 (al guardar) y por Button3 (todos los muros).
    Private Sub VerificarMuro(Elemento As Muro)

        For j = 0 To Elemento.Lista_Secciones.Count - 1
            Dim seccion = Elemento.Lista_Secciones(j)

                    '----- Verificación Cuantias minimas ---------
                    seccion.fy = 420
                    Dim Ver_Cuantia = FuncionCorteLimite(seccion.tw_Planos, seccion.Lw_Planos, seccion.fc, seccion.Vu)
                    seccion.Rho_Min_L = Ver_Cuantia(0)
                    seccion.Rho_Min_T = Ver_Cuantia(1)
                    seccion.V_Limite_Cuantia = Ver_Cuantia(2)

                    '------ Verificación a Flexo-Compresión ---------
                    ' F_Flexo_* = factor DEFINITIVO (cuantías + diagrama de interacción,
                    ' MurosResumenService.FactorFlexoDefinitivo). El DI ya está calculado:
                    ' VerificarMuro corre después de armar el diagrama.
                    seccion.F_Flexo_Top = CSng(Math.Round(MurosResumenService.FlexoExtremo(seccion, True).FDef, 2))
                    seccion.F_Flexo_Bot = CSng(Math.Round(MurosResumenService.FlexoExtremo(seccion, False).FDef, 2))

                    '----- Verificación a Cortante ----------
                    Dim Rev_Cortante = FuncionCortante(seccion.tw_Planos, seccion.Lw_Planos, seccion.fc, 420, seccion.Rho_H_col, seccion.Vu)
                    seccion.Vc = Rev_Cortante(1)
                    seccion.Vs = Rev_Cortante(2)
                    seccion.Vn = Rev_Cortante(3)
                    seccion.F_Cortante = Rev_Cortante(4)

                    seccion.AsH_Req_Top = seccion.Rho_Min_T * seccion.tw_Planos * 10000

                    '----- Cálculo interno de c y σ por ARCO --------
                    ' c (C.21.9.6.2): SOLO combinaciones de sismo principal en la
                    '   dirección del muro — consistentes con el δu de esa dirección.
                    ' σ (C.21.9.6.3): TODAS las combinaciones de diseño, cada una
                    '   por separado.
                    ' Se limpian los valores de la corrida anterior: si este muro ya no
                    ' tiene combinaciones en su dirección, no debe quedar un c viejo.
                    seccion.C_I_Top_ARCO = 0 : seccion.C_D_Top_ARCO = 0
                    seccion.C_I_Bot_ARCO = 0 : seccion.C_D_Bot_ARCO = 0
                    seccion.Combo_C_I_Top = "" : seccion.Combo_C_D_Top = ""
                    seccion.Combo_C_I_Bot = "" : seccion.Combo_C_D_Bot = ""
                    ' Combo_Esf_* vacío = "ARCO no calculó σ en ese lado" (SigmaChequeo).
                    seccion.Combo_Esf_Top = "" : seccion.Combo_Esf_Bot = ""
                    seccion.Esf_I_Top_ARCO = 0 : seccion.Esf_D_Top_ARCO = 0
                    seccion.Esf_I_Bot_ARCO = 0 : seccion.Esf_D_Bot_ARCO = 0

                    Dim combosEsf = MuroCService.ResolverCombinacionesEsfuerzo(proyecto.Elementos.Muros)
                    Dim cTopARCO As MuroCService.ResultadoC = Nothing
                    Dim cBotARCO As MuroCService.ResultadoC = Nothing
                    If Not MuroCService.CalcularC_SeccionPorDireccion(seccion, proyecto.Elementos.Muros, cTopARCO, cBotARCO) Then
                        Logger.Warning("Form_06_00_PagInfoMuros.VerificarMuro",
                            $"{Elemento.Name} / {seccion.Piso}: sin combinaciones de sismo {seccion.Direccion_Muro} " &
                            "para c (C.21.9.6.2). Se usa el c de ETABS si existe.")
                    End If

                    ' Esfuerzos máximos por ARCO con distinción I vs D.
                    ' Esf_I = max σ_I sobre todas las combinaciones (borde izq comprimido);
                    ' Esf_D = max σ_D (borde der comprimido). Como σ depende del signo
                    ' de M3, un borde toma su máximo con combos M3<0 y el otro con M3>0.
                    Dim detTop = MuroCService.DetalleCombinaciones_UnLado(
                        seccion, combosEsf, MuroService.RefuerzoParaDI(seccion, True), esTop:=True)
                    Dim detBot = MuroCService.DetalleCombinaciones_UnLado(
                        seccion, combosEsf, MuroService.RefuerzoParaDI(seccion, False), esTop:=False)

                    If detTop.Any() Then
                        seccion.Esf_I_Top_ARCO = detTop.Max(Function(d) d.Sigma_I)
                        seccion.Esf_D_Top_ARCO = detTop.Max(Function(d) d.Sigma_D)
                        seccion.Combo_Esf_Top = detTop.OrderByDescending(
                            Function(d) Math.Max(d.Sigma_I, d.Sigma_D)).First().Combo
                    End If
                    If detBot.Any() Then
                        seccion.Esf_I_Bot_ARCO = detBot.Max(Function(d) d.Sigma_I)
                        seccion.Esf_D_Bot_ARCO = detBot.Max(Function(d) d.Sigma_D)
                        seccion.Combo_Esf_Bot = detBot.OrderByDescending(
                            Function(d) Math.Max(d.Sigma_I, d.Sigma_D)).First().Combo
                    End If
                    If cTopARCO IsNot Nothing Then
                        seccion.C_I_Top_ARCO = cTopARCO.C_Max
                        seccion.C_D_Top_ARCO = cTopARCO.C_Max
                        seccion.Combo_C_I_Top = cTopARCO.Combo_Gobernante
                        seccion.Combo_C_D_Top = cTopARCO.Combo_Gobernante
                        seccion.Pu_Gob_Top = cTopARCO.Pu_Gob
                        seccion.Mu_Gob_Top = cTopARCO.Mu_Gob
                        seccion.Vu_Gob_Top = cTopARCO.Vu_Gob
                    End If
                    If cBotARCO IsNot Nothing Then
                        seccion.C_I_Bot_ARCO = cBotARCO.C_Max
                        seccion.C_D_Bot_ARCO = cBotARCO.C_Max
                        seccion.Combo_C_I_Bot = cBotARCO.Combo_Gobernante
                        seccion.Combo_C_D_Bot = cBotARCO.Combo_Gobernante
                        seccion.Pu_Gob_Bot = cBotARCO.Pu_Gob
                        seccion.Mu_Gob_Bot = cBotARCO.Mu_Gob
                        seccion.Vu_Gob_Bot = cBotARCO.Vu_Gob
                    End If

                    '----- Verificacion de los elementos de borde --------------
                    seccion.EB_I_Top.Tipo_EB_Col = ""
                    seccion.EB_I_Bot.Tipo_EB_Col = ""
                    seccion.EB_D_Top.Tipo_EB_Col = ""
                    seccion.EB_D_Bot.Tipo_EB_Col = ""

                    Dim D_Techo As Single = proyecto.Elementos.Muros.D_Techo_X
                    If seccion.Direccion_Muro = eNumeradores.eDireccion.Y Then
                        D_Techo = proyecto.Elementos.Muros.D_Techo_Y
                    End If
                    seccion.C_Limite = EB_C(proyecto.ParametrosSismicos.NDE, D_Techo, Elemento.Hw, seccion.Lw_Planos)

                    ' Selecciona la fuente de c para el chequeo según la opción del usuario.
                    ' Por defecto ARCO; si hay cero (sin combos cargados o sin diseño), cae a ETABS.
                    Dim usarARCO As Boolean = (proyecto.Elementos.Muros.Opt_Fuente_C_Chequeo = cMuros.eFuenteC.ARCO)
                    Dim cIT = If(usarARCO AndAlso seccion.C_I_Top_ARCO > 0, seccion.C_I_Top_ARCO, seccion.C_I_Top)
                    Dim cIB = If(usarARCO AndAlso seccion.C_I_Bot_ARCO > 0, seccion.C_I_Bot_ARCO, seccion.C_I_Bot)
                    Dim cDT = If(usarARCO AndAlso seccion.C_D_Top_ARCO > 0, seccion.C_D_Top_ARCO, seccion.C_D_Top)
                    Dim cDB = If(usarARCO AndAlso seccion.C_D_Bot_ARCO > 0, seccion.C_D_Bot_ARCO, seccion.C_D_Bot)
                    Dim factorCLim As Single = If(proyecto.Elementos.Muros.Opt_Factor_CLim > 0, proyecto.Elementos.Muros.Opt_Factor_CLim, 0.9F)
                    Dim aplicarDef As Boolean = (proyecto.Elementos.Muros.Opt_Metodo_EB <> cMuros.eMetodoEB.Esfuerzos)
                    Dim aplicarEsf As Boolean = (proyecto.Elementos.Muros.Opt_Metodo_EB <> cMuros.eMetodoEB.Deformaciones)
                    seccion.Chequeo_EB_I_Top_Def = "No requiere"
                    seccion.Chequeo_EB_I_Bot_Def = "No requiere"
                    seccion.Chequeo_EB_D_Top_Def = "No requiere"
                    seccion.Chequeo_EB_D_Bot_Def = "No requiere"

                    seccion.EB_I_Top.Tipo_EB_Req = "No requiere"
                    seccion.EB_I_Bot.Tipo_EB_Req = "No requiere"
                    seccion.EB_D_Top.Tipo_EB_Req = "No requiere"
                    seccion.EB_D_Bot.Tipo_EB_Req = "No requiere"

                    seccion.EB_I_Top.L_EB_Req = 0
                    seccion.EB_I_Bot.L_EB_Req = 0
                    seccion.EB_D_Top.L_EB_Req = 0
                    seccion.EB_D_Bot.L_EB_Req = 0

                    seccion.Req_EB_I_Top_Esp = False
                    seccion.Req_EB_I_Bot_Esp = False
                    seccion.Req_EB_D_Top_Esp = False
                    seccion.Req_EB_D_Bot_Esp = False

                    seccion.Req_EB_I_Top_NoEsp = False
                    seccion.Req_EB_I_Bot_NoEsp = False
                    seccion.Req_EB_D_Top_NoEsp = False
                    seccion.Req_EB_D_Bot_NoEsp = False

                    ' El chequeo por sección se evalúa SIEMPRE: cada sección donde
                    ' c > c_lim/φ se marca como "Requiere por deformaciones", de modo
                    ' que tabla y veredicto global sean consistentes (la vista por
                    ' sección y el acumulador leen el mismo flag).
                    ' La opción Opt_Chequeo_C (SoloSeccionCritica / Todos / Automática)
                    ' solo afecta cómo se acumula LV_Req_Def en AcumularLVEB — no si
                    ' una sección se marca Requiere individualmente.

                    If aplicarDef AndAlso seccion.C_Limite / factorCLim < cIT Then
                        seccion.EB_I_Top.L_EB_Req = Math.Max(cIT - 0.1 * seccion.Lw_Planos, cIT / 2)
                        seccion.Chequeo_EB_I_Top_Def = "Requiere"
                        seccion.EB_I_Top.Tipo_EB_Req = "Especial"
                        seccion.Req_EB_I_Top_Esp = True
                    End If

                    If aplicarDef AndAlso seccion.C_Limite / factorCLim < cIB Then
                        seccion.EB_I_Bot.L_EB_Req = Math.Max(cIB - 0.1 * seccion.Lw_Planos, cIB / 2)
                        seccion.Chequeo_EB_I_Bot_Def = "Requiere"
                        seccion.EB_I_Bot.Tipo_EB_Req = "Especial"
                        seccion.Req_EB_I_Bot_Esp = True
                    End If

                    If aplicarDef AndAlso seccion.C_Limite / factorCLim < cDT Then
                        seccion.EB_D_Top.L_EB_Req = Math.Max(cDT - 0.1 * seccion.Lw_Planos, cDT / 2)
                        seccion.Chequeo_EB_D_Top_Def = "Requiere"
                        seccion.EB_D_Top.Tipo_EB_Req = "Especial"
                        seccion.Req_EB_D_Top_Esp = True
                    End If

                    If aplicarDef AndAlso seccion.C_Limite / factorCLim < cDB Then
                        seccion.EB_D_Bot.L_EB_Req = Math.Max(cDB - 0.1 * seccion.Lw_Planos, cDB / 2)
                        seccion.Chequeo_EB_D_Bot_Def = "Requiere"
                        seccion.EB_D_Bot.Tipo_EB_Req = "Especial"
                        seccion.Req_EB_D_Bot_Esp = True
                    End If

                    ' Criterio por esfuerzos (C.21.9.6.3): aplica por sección si el usuario lo eligió.
                    ' La fuente de σ sigue la misma opción que c: ARCO (calculado arriba
                    ' con todas las combinaciones de diseño) o ETABS (Pier Design
                    ' Summary). Hasta 2026-11-27 el veredicto usaba SIEMPRE el σ de ETABS
                    ' aunque la opción dijera ARCO. Sin cálculo de ARCO (sin refuerzo o
                    ' sin combinaciones) se cae a ETABS, igual que c.
                    Dim esfIT = MuroCService.SigmaChequeo(seccion, esIzquierdo:=True, esTop:=True, usarARCO:=usarARCO)
                    Dim esfDT = MuroCService.SigmaChequeo(seccion, esIzquierdo:=False, esTop:=True, usarARCO:=usarARCO)
                    Dim esfIB = MuroCService.SigmaChequeo(seccion, esIzquierdo:=True, esTop:=False, usarARCO:=usarARCO)
                    Dim esfDB = MuroCService.SigmaChequeo(seccion, esIzquierdo:=False, esTop:=False, usarARCO:=usarARCO)
                    Dim Rev_EB_Esf_I_Top = EB_Esf(proyecto.ParametrosSismicos.NDE, Elemento.Hw, seccion.Lw_Planos, seccion.fc, esfIT)
                    Dim Rev_EB_Esf_I_Bot = EB_Esf(proyecto.ParametrosSismicos.NDE, Elemento.Hw, seccion.Lw_Planos, seccion.fc, esfIB)
                    Dim Rev_EB_Esf_D_Top = EB_Esf(proyecto.ParametrosSismicos.NDE, Elemento.Hw, seccion.Lw_Planos, seccion.fc, esfDT)
                    Dim Rev_EB_Esf_D_Bot = EB_Esf(proyecto.ParametrosSismicos.NDE, Elemento.Hw, seccion.Lw_Planos, seccion.fc, esfDB)

                    seccion.Esf_max = Rev_EB_Esf_I_Top(1)
                    seccion.Esf_Lim = Rev_EB_Esf_I_Top(2)

                    seccion.Chequeo_EB_I_Top_Esf = If(aplicarEsf, Rev_EB_Esf_I_Top(0), "No requiere")
                    If aplicarEsf AndAlso seccion.Chequeo_EB_I_Top_Esf = "Requiere" Then
                        seccion.EB_I_Top.Tipo_EB_Req = "Especial"
                        seccion.EB_I_Top.L_EB_Req = Math.Max(cIT - 0.1 * seccion.Lw_Planos, cIT / 2)
                        seccion.Req_EB_I_Top_Esp = True
                    End If

                    seccion.Chequeo_EB_I_Bot_Esf = If(aplicarEsf, Rev_EB_Esf_I_Bot(0), "No requiere")
                    If aplicarEsf AndAlso seccion.Chequeo_EB_I_Bot_Esf = "Requiere" Then
                        seccion.EB_I_Bot.Tipo_EB_Req = "Especial"
                        seccion.EB_I_Bot.L_EB_Req = Math.Max(cIB - 0.1 * seccion.Lw_Planos, cIB / 2)
                        seccion.Req_EB_I_Bot_Esp = True
                    End If

                    seccion.Chequeo_EB_D_Top_Esf = If(aplicarEsf, Rev_EB_Esf_D_Top(0), "No requiere")
                    If aplicarEsf AndAlso seccion.Chequeo_EB_D_Top_Esf = "Requiere" Then
                        seccion.EB_D_Top.Tipo_EB_Req = "Especial"
                        seccion.EB_D_Top.L_EB_Req = Math.Max(cDT - 0.1 * seccion.Lw_Planos, cDT / 2)
                        seccion.Req_EB_D_Top_Esp = True
                    End If

                    seccion.Chequeo_EB_D_Bot_Esf = If(aplicarEsf, Rev_EB_Esf_D_Bot(0), "No requiere")
                    If aplicarEsf AndAlso seccion.Chequeo_EB_D_Bot_Esf = "Requiere" Then
                        seccion.EB_D_Bot.Tipo_EB_Req = "Especial"
                        seccion.EB_D_Bot.L_EB_Req = Math.Max(cDB - 0.1 * seccion.Lw_Planos, cDB / 2)
                        seccion.Req_EB_D_Bot_Esp = True
                    End If

                    Dim Ash_H_EBI_Top = AceroH_EB(proyecto.ParametrosSismicos.NDE, seccion.EB_I_Top, seccion.tw_Planos, seccion.fc, seccion.fy)
                    Dim Ash_H_EBI_Bot = AceroH_EB(proyecto.ParametrosSismicos.NDE, seccion.EB_I_Bot, seccion.tw_Planos, seccion.fc, seccion.fy)
                    seccion.EB_I_Top.RefH_Req = Ash_H_EBI_Top(1)
                    seccion.EB_I_Bot.RefH_Req = Ash_H_EBI_Bot(1)

                    Dim Ash_H_EBD_Top = AceroH_EB(proyecto.ParametrosSismicos.NDE, seccion.EB_D_Top, seccion.tw_Planos, seccion.fc, seccion.fy)
                    Dim Ash_H_EBD_Bot = AceroH_EB(proyecto.ParametrosSismicos.NDE, seccion.EB_D_Bot, seccion.tw_Planos, seccion.fc, seccion.fy)
                    seccion.EB_D_Top.RefH_Req = Ash_H_EBD_Top(1)
                    seccion.EB_D_Bot.RefH_Req = Ash_H_EBD_Bot(1)

                    If 0 < seccion.EB_I_Top.RefH.Separacion And seccion.EB_I_Top.RefH.Separacion <= Ash_H_EBI_Top(0) / 1000 Then
                        seccion.EB_I_Top.Tipo_EB_Col = "Especial"
                    ElseIf Ash_H_EBI_Top(0) / 1000 <= seccion.EB_I_Top.RefH.Separacion And seccion.EB_I_Top.RefH.Separacion > 0 Then
                        seccion.EB_I_Top.Tipo_EB_Col = "No especial"
                        If seccion.EB_I_Top.Tipo_EB_Req = "No especial" Then
                            seccion.EB_I_Top.RefH_Req = (Math.Round(seccion.EB_I_Top.L_EB / 0.35, 0) + 1) * 32
                        ElseIf seccion.EB_I_Top.Tipo_EB_Req = "No requiere" Then
                            seccion.EB_I_Top.RefH_Req = 0
                        End If
                    End If

                    If 0 < seccion.EB_I_Bot.RefH.Separacion And seccion.EB_I_Bot.RefH.Separacion <= Ash_H_EBI_Bot(0) / 1000 Then
                        seccion.EB_I_Bot.Tipo_EB_Col = "Especial"
                    ElseIf Ash_H_EBI_Top(0) / 1000 <= seccion.EB_I_Bot.RefH.Separacion And seccion.EB_I_Bot.RefH.Separacion > 0 Then
                        seccion.EB_I_Bot.Tipo_EB_Col = "No especial"
                        If seccion.EB_I_Bot.Tipo_EB_Req = "No especial" Then
                            seccion.EB_I_Bot.RefH_Req = (Math.Round(seccion.EB_I_Bot.L_EB / 0.35, 0) + 1) * 32
                        ElseIf seccion.EB_I_Bot.Tipo_EB_Req = "No requiere" Then
                            seccion.EB_I_Bot.RefH_Req = 0
                        End If
                    End If

                    If 0 < seccion.EB_D_Top.RefH.Separacion And seccion.EB_D_Top.RefH.Separacion <= Ash_H_EBD_Top(0) / 1000 Then
                        seccion.EB_D_Top.Tipo_EB_Col = "Especial"
                    ElseIf Ash_H_EBI_Top(0) / 1000 <= seccion.EB_D_Top.RefH.Separacion And seccion.EB_D_Top.RefH.Separacion > 0 Then
                        seccion.EB_D_Top.Tipo_EB_Col = "No especial"
                        If seccion.EB_D_Top.Tipo_EB_Req = "No especial" Then
                            seccion.EB_D_Top.RefH_Req = (Math.Round(seccion.EB_D_Top.L_EB / 0.35, 0) + 1) * 32
                        ElseIf seccion.EB_D_Top.Tipo_EB_Req = "No requiere" Then
                            seccion.EB_D_Top.RefH_Req = 0
                        End If
                    End If

                    If 0 < seccion.EB_D_Bot.RefH.Separacion And seccion.EB_D_Bot.RefH.Separacion <= Ash_H_EBD_Bot(0) / 1000 Then
                        seccion.EB_D_Bot.Tipo_EB_Col = "Especial"
                    ElseIf Ash_H_EBI_Top(0) / 1000 <= seccion.EB_D_Bot.RefH.Separacion And seccion.EB_D_Bot.RefH.Separacion > 0 Then
                        seccion.EB_D_Bot.Tipo_EB_Col = "No especial"
                        If seccion.EB_D_Bot.Tipo_EB_Req = "No especial" Then
                            seccion.EB_D_Bot.RefH_Req = (Math.Round(seccion.EB_D_Bot.L_EB / 0.35, 0) + 1) * 32
                        ElseIf seccion.EB_D_Bot.Tipo_EB_Req = "No requiere" Then
                            seccion.EB_D_Bot.RefH_Req = 0
                        End If
                    End If

                    If seccion.Req_EB_I_Top_Esp = False And seccion.EB_I_Top.Cuantia_L > 2.8 * 100 / seccion.fy Then
                        seccion.Req_EB_I_Top_NoEsp = True
                        seccion.EB_I_Top.Tipo_EB_Req = "No especial"
                        seccion.EB_I_Top.RefH_Req = (Math.Round(seccion.EB_I_Top.L_EB / 0.35, 0) + 1) * 32
                    End If
                    If seccion.Req_EB_I_Bot_Esp = False And seccion.EB_I_Bot.Cuantia_L > 2.8 * 100 / seccion.fy Then
                        seccion.Req_EB_I_Bot_NoEsp = True
                        seccion.EB_I_Bot.Tipo_EB_Req = "No especial"
                        seccion.EB_I_Bot.RefH_Req = (Math.Round(seccion.EB_I_Bot.L_EB / 0.35, 0) + 1) * 32
                    End If

                    If seccion.Req_EB_D_Top_Esp = False And seccion.EB_D_Top.Cuantia_L > 2.8 * 100 / seccion.fy Then
                        seccion.Req_EB_D_Top_NoEsp = True
                        seccion.EB_D_Top.Tipo_EB_Req = "No especial"
                        seccion.EB_D_Top.RefH_Req = (Math.Round(seccion.EB_D_Top.L_EB / 0.35, 0) + 1) * 32
                    End If
                    If seccion.Req_EB_D_Bot_Esp = False And seccion.EB_D_Bot.Cuantia_L > 2.8 * 100 / seccion.fy Then
                        seccion.Req_EB_D_Bot_NoEsp = True
                        seccion.EB_D_Bot.Tipo_EB_Req = "No especial"
                        seccion.EB_D_Bot.RefH_Req = (Math.Round(seccion.EB_D_Bot.L_EB / 0.35, 0) + 1) * 32
                    End If
        Next

        ' ─── Segunda pasada: acumular correctamente LV_EB a nivel muro ─────
        ' Reemplaza el acumulador defectuoso que solo tomaba el máximo de Altura.
        AcumularLVEB(Elemento, proyecto.Elementos.Muros)

    End Sub

    ' Identifica la sección crítica según la opción del usuario.
    ' Default "SoloSeccionCritica" = la sección de menor Coor_Z_Bot (la base).
    Private Function EsSeccionCritica(sec As SeccionMuro, muro As Muro,
                                       modo As cMuros.eChequeoC) As Boolean
        If muro Is Nothing OrElse muro.Lista_Secciones Is Nothing OrElse muro.Lista_Secciones.Count = 0 Then Return False

        Select Case modo
            Case cMuros.eChequeoC.TodosPisos
                Return True
            Case cMuros.eChequeoC.AutomaticaEnvolvente
                ' Mayor demanda flexión: la que tenga Mu_Gob máxima en Top o Bot
                Dim muMaxSec = muro.Lista_Secciones.OrderByDescending(
                    Function(s) Math.Max(s.Mu_Gob_Top, s.Mu_Gob_Bot)).First()
                Return muMaxSec Is sec
            Case Else   ' SoloSeccionCritica
                Dim baseSec = muro.Lista_Secciones.OrderBy(Function(s) s.Coor_Z_Bot).First()
                Return baseSec Is sec
        End Select
    End Function

    ' Acumula LV_EB_?_Req_Def/Esf y LV_EB_?_Col_Esp/NoEsp recorriendo las
    ' secciones de abajo a arriba, sumando alturas contiguas donde se requiere.
    ' Aplica el mínimo prescriptivo max(Lw, Mu/(4·Vu)) desde la sección crítica
    ' si Opt_Aplicar_LwMu4Vu = True. Aplica descontinuación por σ < 0.15·fc
    ' en el método por esfuerzos si Opt_Descontinuar_015fc = True.
    Private Sub AcumularLVEB(muro As Muro, muros As cMuros)
        muro.LV_EB_I_Req_Def = 0
        muro.LV_EB_I_Req_Esf = 0
        muro.LV_EB_I_Col_Esp = 0
        muro.LV_EB_I_Col_NoEsp = 0
        muro.LV_EB_D_Req_Def = 0
        muro.LV_EB_D_Req_Esf = 0
        muro.LV_EB_D_Col_Esp = 0
        muro.LV_EB_D_Col_NoEsp = 0

        If muro.Lista_Secciones Is Nothing OrElse muro.Lista_Secciones.Count = 0 Then Return

        ' Ordenar secciones de la base hacia el tope (menor Z primero).
        Dim secs = muro.Lista_Secciones.OrderBy(Function(s) s.Coor_Z_Bot).ToList()

        ' LV requerida: por criterio de deformaciones usamos SIEMPRE las alturas
        ' contiguas desde la base (el minimo prescriptivo max(Lw, Mu/4Vu) se agrega
        ' después si está activo). La opción Opt_Chequeo_C queda para efectos
        ' informativos; la norma no permite "saltar" secciones intermedias.
        Dim fnReqDefI = Function(s As SeccionMuro) s.Chequeo_EB_I_Top_Def = "Requiere" OrElse s.Chequeo_EB_I_Bot_Def = "Requiere"
        Dim fnReqEsfI = Function(s As SeccionMuro) s.Chequeo_EB_I_Top_Esf = "Requiere" OrElse s.Chequeo_EB_I_Bot_Esf = "Requiere"
        Dim fnReqDefD = Function(s As SeccionMuro) s.Chequeo_EB_D_Top_Def = "Requiere" OrElse s.Chequeo_EB_D_Bot_Def = "Requiere"
        Dim fnReqEsfD = Function(s As SeccionMuro) s.Chequeo_EB_D_Top_Esf = "Requiere" OrElse s.Chequeo_EB_D_Bot_Esf = "Requiere"

        muro.LV_EB_I_Req_Def = AcumularAlturasContiguas(secs, fnReqDefI, Nothing)
        muro.LV_EB_I_Req_Esf = AcumularAlturasContiguas(secs, fnReqEsfI, Nothing)
        muro.LV_EB_D_Req_Def = AcumularAlturasContiguas(secs, fnReqDefD, Nothing)
        muro.LV_EB_D_Req_Esf = AcumularAlturasContiguas(secs, fnReqEsfD, Nothing)

        ' Descontinuación por 0.15·fc en método por esfuerzos:
        ' truncar LV_Req_Esf hasta donde el esfuerzo máximo de las secciones consecutivas
        ' siga encima de 0.15·fc. (Ya está implícito en Chequeo_*_Esf porque EB_Esf solo
        ' marca "Requiere" si σ > σ_max — el 0.15·fc es σ_lim, usado como umbral de descontinuación.)
        ' La función EB_Esf existente aplica σ > σ_max/0.9; así que el criterio de 0.15·fc
        ' no interviene hoy en el flag "Requiere". Lo dejamos como mejora futura.

        ' LV colocada: alturas contiguas desde la base donde el refuerzo transversal cumple.
        muro.LV_EB_I_Col_Esp = AcumularAlturasContiguas(secs, Function(s) s.EB_I_Top.Tipo_EB_Col = "Especial" OrElse s.EB_I_Bot.Tipo_EB_Col = "Especial",
                                                         Nothing)
        muro.LV_EB_I_Col_NoEsp = AcumularAlturasContiguas(secs, Function(s) s.EB_I_Top.Tipo_EB_Col = "No especial" OrElse s.EB_I_Bot.Tipo_EB_Col = "No especial",
                                                           Nothing)
        muro.LV_EB_D_Col_Esp = AcumularAlturasContiguas(secs, Function(s) s.EB_D_Top.Tipo_EB_Col = "Especial" OrElse s.EB_D_Bot.Tipo_EB_Col = "Especial",
                                                         Nothing)
        muro.LV_EB_D_Col_NoEsp = AcumularAlturasContiguas(secs, Function(s) s.EB_D_Top.Tipo_EB_Col = "No especial" OrElse s.EB_D_Bot.Tipo_EB_Col = "No especial",
                                                           Nothing)

        ' Mínimo prescriptivo NSR-10 C.21.9.6.2: LV ≥ max(Lw, Mu/(4·Vu))
        ' Cotas defensivas:
        '   • Si Vu < umbral (1% de V_max_sísmico o 1 kN), ignorar Mu/(4·Vu)
        '     porque la combinación gobernante tiene cortante despreciable y la
        '     fórmula pierde sentido físico. Se usa solo Lw.
        '   • LvMin se topa con Hw (altura total del muro). Nunca puede exceder
        '     la altura real; valores mayores son artefacto numérico.
        If muros.Opt_Aplicar_LwMu4Vu Then
            Dim secBase = secs(0)
            Dim LwBase As Single = secBase.Lw_Planos
            Dim Mu As Single = Math.Max(secBase.Mu_Gob_Top, secBase.Mu_Gob_Bot)
            Dim Vu As Single = Math.Max(secBase.Vu_Gob_Top, secBase.Vu_Gob_Bot)

            Dim umbralVu As Single = Math.Max(1.0F, 0.01F * muro.Vmax_S)
            Dim LvMin As Single = LwBase
            If Vu > umbralVu Then
                LvMin = Math.Max(LvMin, Mu / (4.0F * Vu))
            End If

            If muro.Hw > 0 Then LvMin = Math.Min(LvMin, muro.Hw)

            Dim hayReqDef_I As Boolean = (muro.LV_EB_I_Req_Def > 0)
            Dim hayReqDef_D As Boolean = (muro.LV_EB_D_Req_Def > 0)
            If hayReqDef_I Then muro.LV_EB_I_Req_Def = Math.Max(muro.LV_EB_I_Req_Def, LvMin)
            If hayReqDef_D Then muro.LV_EB_D_Req_Def = Math.Max(muro.LV_EB_D_Req_Def, LvMin)
        End If
    End Sub

    ' Recorre las secciones (ordenadas de abajo a arriba) y acumula alturas
    ' consecutivas mientras el predicado activaCheck sea True. Si no se cumple
    ' en la primera sección, busca la primera que lo cumpla y arranca ahí.
    '
    ' Importante: usa (Coor_Z_Top - Coor_Z_Bot) como altura real del piso.
    ' NO usar s.Altura, que en ARCO guarda la cota Z absoluta del tope (nombre
    ' desafortunado) y hacía que LV_Col diera números absurdos (p. ej. 170 m
    ' para un muro de 33 m porque sumaba 3+6+9+...+33).
    Private Function AcumularAlturasContiguas(secs As List(Of SeccionMuro),
                                               activa As Func(Of SeccionMuro, Boolean),
                                               Optional activaCheck As Func(Of SeccionMuro, Boolean) = Nothing) As Single
        If secs Is Nothing OrElse secs.Count = 0 Then Return 0
        Dim total As Single = 0
        Dim arranco As Boolean = False
        For Each s In secs
            Dim act = activa(s)
            If activaCheck IsNot Nothing AndAlso Not act Then act = activaCheck(s)
            If act Then
                arranco = True
                Dim h As Single = s.Coor_Z_Top - s.Coor_Z_Bot
                If h <= 0 Then h = s.Altura   ' fallback para datos legacy sin Coor_Z_*
                total += h
            ElseIf arranco Then
                Exit For
            End If
        Next
        Return total
    End Function

    Private Sub Button3_Click(sender As Object, e As EventArgs) Handles Button3.Click
        Try
            For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                VerificarMuro(proyecto.Elementos.Muros.Lista_Muros(i))
            Next

        Catch ex As Exception

        Finally
            If proyecto.Elementos.Muros.Lista_Muros.Count > 0 Then
                For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                    Form_06_01_ResultadosMuros.Combo_Elementos.Items.Add(proyecto.Elementos.Muros.Lista_Muros(i).Label)
                Next
                Form_06_01_ResultadosMuros.Combo_Elementos.Text = proyecto.Elementos.Muros.Lista_Muros(0).Label
            End If

            Form_06_01_ResultadosMuros.Show()
            Form_06_01_ResultadosMuros.WindowState = FormWindowState.Maximized

        End Try

    End Sub

    Private Sub Op_SeccionSimilar_CheckedChanged(sender As Object, e As EventArgs) Handles Op_SeccionSimilar.CheckedChanged
        C_Lista_Secciones_Principales.Items.Clear()

        If Op_SeccionSimilar.Checked Then
            Dim muroActualName As String = If(Combo_Elementos.Text, "")
            For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1
                Dim muro = proyecto.Elementos.Muros.Lista_Muros(i)
                If muro.Name = muroActualName Then Continue For
                If muro.Ref_Modificado_Muros Then
                    C_Lista_Secciones_Principales.Items.Add(muro.Label)
                End If
            Next
            C_Lista_Secciones_Principales.Enabled = True
        Else
            C_Lista_Secciones_Principales.Enabled = False
        End If
    End Sub

    Private Sub C_Lista_Secciones_Principales_SelectedIndexChanged(sender As Object, e As EventArgs) Handles C_Lista_Secciones_Principales.SelectedIndexChanged

        If Op_SeccionSimilar.Checked = True Then

            Tabla_Info_Seccion.Rows.Clear()
            Tabla_Info_EBorde.Rows.Clear()

            Dim Elemento = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Label = C_Lista_Secciones_Principales.Text)
            Dim Seccion = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Label = C_Lista_Secciones_Principales.Text).Lista_Secciones

            For i = 0 To (Seccion.Count - 1) * 2 + 1
                Tabla_Info_Seccion.Rows.Add()
                Tabla_Info_EBorde.Rows.Add()
            Next
            Tabla_Info_Seccion.Refresh()
            Tabla_Info_EBorde.Refresh()


            For i = 0 To ((Seccion.Count - 1) * 2) Step 2
                Tabla_Info_Seccion.Rows(i).Cells(0).Value = Seccion(i / 2).Piso
                Tabla_Info_Seccion.Rows(i).Cells(1).Value = Seccion(i / 2).fc
                Tabla_Info_Seccion.Rows(i).Cells(2).Value = Seccion(i / 2).tw_Planos
                Tabla_Info_Seccion.Rows(i).Cells(3).Value = Seccion(i / 2).Lw_Planos
                Tabla_Info_Seccion.Rows(i).Cells(4).Value = "Top"
                Tabla_Info_Seccion.Rows(i + 1).Cells(4).Value = "Bottom"

                If Seccion(i / 2).S_Patron = False Then
                    Tabla_Info_Seccion.Rows(i).Cells(5).Value = "None"
                    Tabla_Info_Seccion.Rows(i + 1).Cells(5).Value = "None"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Patron).Value = "None"
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.Patron).Value = "None"
                Else
                    Tabla_Info_Seccion.Rows(i).Cells(5).Value = "Si"
                    Tabla_Info_Seccion.Rows(i + 1).Cells(5).Value = "Si"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Patron).Value = "Si"
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.Patron).Value = "Si"
                End If

                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Piso).Value = Seccion(i / 2).Piso
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Fc).Value = Seccion(i / 2).fc
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Tw).Value = Seccion(i / 2).tw_Planos
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Lw).Value = Seccion(i / 2).Lw_Planos
                Tabla_Info_EBorde.Rows(i).Cells(ColEB.Estacion).Value = "Top"
                Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.Estacion).Value = "Bottom"

                If proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Label = C_Lista_Secciones_Principales.Text).Ref_Modificado_Muros = False Then

                    For j = 7 To 14

                        Tabla_Info_Seccion.Rows(i).Cells(j).Value = 0
                        Tabla_Info_Seccion.Rows(i + 1).Cells(j).Value = 0

                        Tabla_Info_EBorde.Rows(i).Cells(j + 1).Value = 0
                        Tabla_Info_EBorde.Rows(i + 1).Cells(j + 1).Value = 0

                        Tabla_Info_EBorde.Rows(i).Cells(j + 14).Value = 0
                        Tabla_Info_EBorde.Rows(i + 1).Cells(j + 14).Value = 0

                    Next

                    Tabla_Info_Seccion.Rows(i).Cells(5).Value = "None"
                    Tabla_Info_Seccion.Rows(i).Cells(6).Value = ""
                    Tabla_Info_Seccion.Rows(i).Cells(18).Value = 0

                    Tabla_Info_Seccion.Rows(i).Cells(15).Value = "None"
                    Tabla_Info_Seccion.Rows(i).Cells(16).Value = "0"
                    Tabla_Info_Seccion.Rows(i).Cells(17).Value = "None"
                    Tabla_Info_Seccion.Rows(i).Cells(19).Value = "0"

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Patron).Value = "None"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.Similar).Value = ""
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Lh).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Ramas).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_AsEq).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Lh).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B10).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Ramas).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_AsEq).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Sep).Value = 0

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_BarraRamas).Value = "#2"
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Sep).Value = 0
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_BarraRamas).Value = "#2"

                Else

                    Tabla_Info_Seccion.Rows(i).Cells(7).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_2
                    Tabla_Info_Seccion.Rows(i).Cells(8).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_3
                    Tabla_Info_Seccion.Rows(i).Cells(9).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_4
                    Tabla_Info_Seccion.Rows(i).Cells(10).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_5
                    Tabla_Info_Seccion.Rows(i).Cells(11).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_6
                    Tabla_Info_Seccion.Rows(i).Cells(12).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_7
                    Tabla_Info_Seccion.Rows(i).Cells(13).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_8
                    Tabla_Info_Seccion.Rows(i).Cells(14).Value = Seccion(i / 2).Refuerzo_Muro_Top.Barras_10

                    Tabla_Info_Seccion.Rows(i + 1).Cells(7).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_2
                    Tabla_Info_Seccion.Rows(i + 1).Cells(8).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_3
                    Tabla_Info_Seccion.Rows(i + 1).Cells(9).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_4
                    Tabla_Info_Seccion.Rows(i + 1).Cells(10).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_5
                    Tabla_Info_Seccion.Rows(i + 1).Cells(11).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_6
                    Tabla_Info_Seccion.Rows(i + 1).Cells(12).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_7
                    Tabla_Info_Seccion.Rows(i + 1).Cells(13).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_8
                    Tabla_Info_Seccion.Rows(i + 1).Cells(14).Value = Seccion(i / 2).Refuerzo_Muro_Bottom.Barras_10

                    Tabla_Info_Seccion.Rows(i).Cells(15).Value = Seccion(i / 2).Malla.Malla
                    Tabla_Info_Seccion.Rows(i).Cells(16).Value = Convert.ToString(Seccion(i / 2).Malla.Capas)
                    Tabla_Info_Seccion.Rows(i).Cells(17).Value = Seccion(i / 2).RefH_W_Col.Acero
                    Tabla_Info_Seccion.Rows(i).Cells(18).Value = Seccion(i / 2).RefH_W_Col.Separacion
                    Tabla_Info_Seccion.Rows(i).Cells(19).Value = Convert.ToString(Seccion(i / 2).RefH_W_Col.Capas)

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Lh).Value = Seccion(i / 2).EB_I_Top.L_EB
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B2).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B3).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B4).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B5).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B6).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B7).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B8).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_B10).Value = Seccion(i / 2).EB_I_Top.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B2).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B3).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B4).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B5).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B6).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B7).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B8).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.I_B10).Value = Seccion(i / 2).EB_I_Bot.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Ramas).Value = Convert.ToString(Seccion(i / 2).EB_I_Top.RefH.Capas)
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_BarraRamas).Value = Seccion(i / 2).EB_I_Top.RefH.Acero
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.I_Sep).Value = Seccion(i / 2).EB_I_Top.RefH.Separacion

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Lh).Value = Seccion(i / 2).EB_D_Top.L_EB

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B2).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B3).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B4).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B5).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B6).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B7).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B8).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_B10).Value = Seccion(i / 2).EB_D_Top.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B2).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_2
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B3).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_3
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B4).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_4
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B5).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_5
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B6).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_6
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B7).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_7
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B8).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_8
                    Tabla_Info_EBorde.Rows(i + 1).Cells(ColEB.D_B10).Value = Seccion(i / 2).EB_D_Bot.Barras_L.Barras_10

                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Ramas).Value = Convert.ToString(Seccion(i / 2).EB_D_Top.RefH.Capas)
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_BarraRamas).Value = Seccion(i / 2).EB_D_Top.RefH.Acero
                    Tabla_Info_EBorde.Rows(i).Cells(ColEB.D_Sep).Value = Seccion(i / 2).EB_D_Top.RefH.Separacion

                End If
            Next


        End If
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As System.Windows.Forms.Message, keyData As System.Windows.Forms.Keys) As Boolean

        ' Verificamos si el control que tiene el foco es un DataGridView.
        Dim focusedControl = Me.ActiveControl

        If TypeOf focusedControl Is DataGridView Then
            Dim dataGridView As DataGridView = DirectCast(focusedControl, DataGridView)

            ' Comprobamos si se ha pulsado la combinación de teclas Ctrl + V.
            If (keyData = (Keys.Control Or Keys.V)) Then
                ' Comprobamos si el contenido del portapapeles es texto.
                If Clipboard.ContainsText() Then
                    ' Recorremos las celdas seleccionadas y pegamos el texto del portapapeles en cada una de ellas.
                    For Each celda As DataGridViewCell In dataGridView.SelectedCells
                        celda.Value = Clipboard.GetText()
                    Next

                    ' Indicamos que hemos manejado la combinación de teclas.
                    Return True
                End If
            End If
        End If

        ' Si no se cumple ninguna de las condiciones anteriores, pasamos al procesamiento predeterminado de comandos.
        Return MyBase.ProcessCmdKey(msg, keyData)

    End Function

    Private Sub VerSecciónMuroToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles VerSecciónMuroToolStripMenuItem.Click

        Dim Elemento As String = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Name
        Dim Seccion = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Name = Combo_Elementos.Text).Lista_Secciones

        Dim b As Single = 0.1
        Dim h As Single = 2.5
        Dim cuantia As Single = 0.0025
        Dim listaRefuerzo As New List(Of RefuerzoSimple)()

        For i As Integer = 1 To 20
            Dim refuerzo As New RefuerzoSimple(
            id_patron:=1,
            name_Barra:=i,
            db:=9.6,
            asb:=71,
            coord_X:=0,
            coord_Y:=-h / 2 + i * (h / 21)
        )
            listaRefuerzo.Add(refuerzo)
        Next

        Dim sRectangularForm As New SRectangular(b, h, cuantia, listaRefuerzo)

        For Each Muro As Muro In proyecto.Elementos.Muros.Lista_Muros
            sRectangularForm.Combo_Seccion.Items.Add(Muro.Name)
        Next

        For Each SeccionMuro As SeccionMuro In Seccion
            sRectangularForm.Combo_Tramos.Items.Add(SeccionMuro.Piso)
        Next

        sRectangularForm.Combo_Estacion.Items.Add("Top")
        sRectangularForm.Combo_Estacion.Items.Add("Bottom")

        sRectangularForm.Show()

    End Sub

#Region " Menú contextual: Aplicar valor a todos los pisos "

    ' Columnas ComboBox que deben mostrar el menú en Tabla_Info_Seccion:
    '   "Column17" = Malla,  "Column15" = As Htal (#)
    Private Shared ReadOnly _colNamesLlenarSeccion As New HashSet(Of String) From {"Column15", "Column17"}

    ' Columnas ComboBox que deben mostrar el menú en Tabla_Info_EBorde:
    '   "DataGridViewComboBoxColumn6" = As Ramas (#) Borde Izq
    '   "DataGridViewComboBoxColumn7" = As Ramas (#) Borde Der
    Private Shared ReadOnly _colNamesLlenarEBorde As New HashSet(Of String) From {"DataGridViewComboBoxColumn6", "DataGridViewComboBoxColumn7"}

    Private _ctxLlenarTable As DataGridView = Nothing
    Private _ctxLlenarColIndex As Integer = -1
    Private _ctxLlenarValue As Object = Nothing
    Private _menuLlenarColumna As ContextMenuStrip

    Private Sub ConfigurarMenuLlenarColumna()
        _menuLlenarColumna = New ContextMenuStrip()
        _menuLlenarColumna.Font = New Font("Microsoft Sans Serif", 9.5F)
        Dim item As New ToolStripMenuItem("Aplicar a todos los pisos")
        AddHandler item.Click, AddressOf MenuLlenarColumna_Click
        _menuLlenarColumna.Items.Add(item)

        AddHandler Tabla_Info_Seccion.CellMouseDown, AddressOf Tabla_CellMouseDown_LlenarColumna
        AddHandler Tabla_Info_EBorde.CellMouseDown, AddressOf Tabla_CellMouseDown_LlenarColumna
    End Sub

    Private Sub Tabla_CellMouseDown_LlenarColumna(sender As Object, e As DataGridViewCellMouseEventArgs)
        If e.Button <> MouseButtons.Right OrElse e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return

        Dim tabla = DirectCast(sender, DataGridView)
        Dim colName = tabla.Columns(e.ColumnIndex).Name

        Dim esTarget As Boolean
        If tabla Is Tabla_Info_Seccion Then
            esTarget = _colNamesLlenarSeccion.Contains(colName)
        ElseIf tabla Is Tabla_Info_EBorde Then
            esTarget = _colNamesLlenarEBorde.Contains(colName)
        Else
            Return
        End If

        If Not esTarget Then Return

        Dim valor = tabla.Rows(e.RowIndex).Cells(e.ColumnIndex).Value
        If valor Is Nothing OrElse String.IsNullOrEmpty(valor.ToString()) Then Return

        _ctxLlenarTable = tabla
        _ctxLlenarColIndex = e.ColumnIndex
        _ctxLlenarValue = valor

        CType(_menuLlenarColumna.Items(0), ToolStripMenuItem).Text =
            String.Format("Aplicar ""{0}"" a todos los pisos", valor.ToString())

        tabla.CurrentCell = tabla.Rows(e.RowIndex).Cells(e.ColumnIndex)
        _menuLlenarColumna.Show(tabla, tabla.PointToClient(Cursor.Position))
    End Sub

    Private Sub MenuLlenarColumna_Click(sender As Object, e As EventArgs)
        If _ctxLlenarTable Is Nothing OrElse _ctxLlenarColIndex < 0 Then Return

        For Each row As DataGridViewRow In _ctxLlenarTable.Rows
            row.Cells(_ctxLlenarColIndex).Value = _ctxLlenarValue
        Next

        _ctxLlenarTable = Nothing
        _ctxLlenarColIndex = -1
        _ctxLlenarValue = Nothing
    End Sub

#End Region

    ' Copia todos los datos de refuerzo del patrón al destino (sección "Similar a").
    Private Sub CopiarRefuerzoDesdePatron(destino As SeccionMuro, patron As SeccionMuro)
        ' Refuerzo longitudinal Top
        destino.Refuerzo_Muro_Top.Barras_2  = patron.Refuerzo_Muro_Top.Barras_2
        destino.Refuerzo_Muro_Top.Barras_3  = patron.Refuerzo_Muro_Top.Barras_3
        destino.Refuerzo_Muro_Top.Barras_4  = patron.Refuerzo_Muro_Top.Barras_4
        destino.Refuerzo_Muro_Top.Barras_5  = patron.Refuerzo_Muro_Top.Barras_5
        destino.Refuerzo_Muro_Top.Barras_6  = patron.Refuerzo_Muro_Top.Barras_6
        destino.Refuerzo_Muro_Top.Barras_7  = patron.Refuerzo_Muro_Top.Barras_7
        destino.Refuerzo_Muro_Top.Barras_8  = patron.Refuerzo_Muro_Top.Barras_8
        destino.Refuerzo_Muro_Top.Barras_10 = patron.Refuerzo_Muro_Top.Barras_10
        ' Refuerzo longitudinal Bottom
        destino.Refuerzo_Muro_Bottom.Barras_2  = patron.Refuerzo_Muro_Bottom.Barras_2
        destino.Refuerzo_Muro_Bottom.Barras_3  = patron.Refuerzo_Muro_Bottom.Barras_3
        destino.Refuerzo_Muro_Bottom.Barras_4  = patron.Refuerzo_Muro_Bottom.Barras_4
        destino.Refuerzo_Muro_Bottom.Barras_5  = patron.Refuerzo_Muro_Bottom.Barras_5
        destino.Refuerzo_Muro_Bottom.Barras_6  = patron.Refuerzo_Muro_Bottom.Barras_6
        destino.Refuerzo_Muro_Bottom.Barras_7  = patron.Refuerzo_Muro_Bottom.Barras_7
        destino.Refuerzo_Muro_Bottom.Barras_8  = patron.Refuerzo_Muro_Bottom.Barras_8
        destino.Refuerzo_Muro_Bottom.Barras_10 = patron.Refuerzo_Muro_Bottom.Barras_10
        ' Malla
        destino.Malla.Tipo_Malla = patron.Malla.Tipo_Malla
        destino.Malla.Malla      = patron.Malla.Malla
        destino.Malla.Capas      = patron.Malla.Capas
        destino.Malla.Acero_T    = patron.Malla.Acero_T
        ' Refuerzo horizontal
        destino.RefH_W_Col.Acero      = patron.RefH_W_Col.Acero
        destino.RefH_W_Col.Capas      = patron.RefH_W_Col.Capas
        destino.RefH_W_Col.Separacion = patron.RefH_W_Col.Separacion
        destino.RefH_W_Col.Acero_T    = patron.RefH_W_Col.Acero_T
        destino.Rho_H_col = patron.Rho_H_col
        destino.AsH_Col   = patron.AsH_Col
        ' Totales y cuantías
        destino.AsT_Top_Col            = patron.AsT_Top_Col
        destino.AsT_Bot_Col            = patron.AsT_Bot_Col
        destino.Cuantia_Top_Col        = patron.Cuantia_Top_Col
        destino.Cuantia_Bot_Col        = patron.Cuantia_Bot_Col
        destino.Cantidad_Barras_Col_Top = patron.Cantidad_Barras_Col_Top
        destino.Cantidad_Barras_Col_Bot = patron.Cantidad_Barras_Col_Bot
        ' Objetos de refuerzo detallado (referencia compartida — solo lectura posterior)
        destino.Refuerzo_Muro_Top_Pr = patron.Refuerzo_Muro_Top_Pr
        destino.Refuerzo_Muro_Bot_Pr = patron.Refuerzo_Muro_Bot_Pr
        ' Listas completas de refuerzo para diagrama
        destino.ListaRefuerzoCompleto_Top = patron.ListaRefuerzoCompleto_Top.ToList()
        destino.ListaRefuerzoCompleto_Bot = patron.ListaRefuerzoCompleto_Bot.ToList()
        ' Elementos de Borde
        CopiarEB(destino.EB_I_Top, patron.EB_I_Top)
        CopiarEB(destino.EB_I_Bot, patron.EB_I_Bot)
        CopiarEB(destino.EB_D_Top, patron.EB_D_Top)
        CopiarEB(destino.EB_D_Bot, patron.EB_D_Bot)
        destino.Req_EB_I_Top_NoEsp = patron.Req_EB_I_Top_NoEsp
        destino.Req_EB_I_Bot_NoEsp = patron.Req_EB_I_Bot_NoEsp
        destino.Req_EB_D_Top_NoEsp = patron.Req_EB_D_Top_NoEsp
        destino.Req_EB_D_Bot_NoEsp = patron.Req_EB_D_Bot_NoEsp
    End Sub

    Private Sub CopiarEB(destino As SeccionMuro.ElementoBorde, patron As SeccionMuro.ElementoBorde)
        destino.L_EB      = patron.L_EB
        destino.L_EB_Req  = patron.L_EB_Req
        destino.Tipo_EB_Col = patron.Tipo_EB_Col
        destino.Tipo_EB_Req = patron.Tipo_EB_Req
        destino.Cuantia_L = patron.Cuantia_L
        destino.Ash       = patron.Ash
        destino.Ash_Req   = patron.Ash_Req
        destino.Barras_L.Barras_2  = patron.Barras_L.Barras_2
        destino.Barras_L.Barras_3  = patron.Barras_L.Barras_3
        destino.Barras_L.Barras_4  = patron.Barras_L.Barras_4
        destino.Barras_L.Barras_5  = patron.Barras_L.Barras_5
        destino.Barras_L.Barras_6  = patron.Barras_L.Barras_6
        destino.Barras_L.Barras_7  = patron.Barras_L.Barras_7
        destino.Barras_L.Barras_8  = patron.Barras_L.Barras_8
        destino.Barras_L.Barras_10 = patron.Barras_L.Barras_10
        destino.RefH.Acero      = patron.RefH.Acero
        destino.RefH.Capas      = patron.RefH.Capas
        destino.RefH.Separacion = patron.RefH.Separacion
        destino.RefH.Acero_T    = patron.RefH.Acero_T
    End Sub

End Class