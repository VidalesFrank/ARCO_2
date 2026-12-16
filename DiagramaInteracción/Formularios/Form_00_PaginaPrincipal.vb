Imports System.Data.OleDb
Imports System.IO
Imports System.Threading.Tasks
Imports System.Windows.Forms.DataVisualization.Charting
Imports ARCO.eNumeradores
Imports ARCO.Funciones_00_Varias
Public Class Form_00_PaginaPrincipal
    '========= CREACIÓN DE PROYECTO ===============
    '----------------------------------------------
    Public Shared proyecto As New Proyecto
    '----------------------------------------------
    Private _hayCambiosPP As Boolean = False

    ' ── Módulo de Pilotes (ventana WPF no modal) ─────────────────────
    ' La ventana edita proyecto.Elementos.Pilotes en memoria y no avisa cada
    ' cambio. Para saber si hay algo sin guardar se compara una firma
    ' (SHA-256 de cPilotes serializado) contra la del último abrir/guardar.
    Private _ventanaPilotes As PiloteOverviewWindow
    Private _firmaPilotes As String

    Private Shared Function FirmaPilotes(p As Proyecto) As String
        If p Is Nothing OrElse p.Elementos Is Nothing OrElse p.Elementos.Pilotes Is Nothing Then Return ""
        Try
            Using ms As New MemoryStream()
                Dim bf As New System.Runtime.Serialization.Formatters.Binary.BinaryFormatter()
                bf.Serialize(ms, p.Elementos.Pilotes)
                Using sha = System.Security.Cryptography.SHA256.Create()
                    Return Convert.ToBase64String(sha.ComputeHash(ms.ToArray()))
                End Using
            End Using
        Catch ex As Exception
            Logger.Error(ex, "Form_00_PaginaPrincipal.FirmaPilotes")
            Return Guid.NewGuid().ToString()   ' ante la duda: "hay cambios"
        End Try
    End Function

    ''' <summary>True si los datos de pilotes cambiaron desde el último abrir/guardar.</summary>
    Private Function PilotesCambiaron() As Boolean
        If _firmaPilotes Is Nothing Then Return False
        Return FirmaPilotes(proyecto) <> _firmaPilotes
    End Function

    ''' <summary>Pasa a _hayCambiosPP lo que se haya cambiado en la ventana de pilotes.</summary>
    Private Sub RegistrarCambiosPilotes()
        If PilotesCambiaron() Then _hayCambiosPP = True
    End Sub

    ''' <summary>Llamar tras guardar o abrir: el estado actual pasa a ser el de referencia.</summary>
    Private Sub FijarFirmaPilotes()
        _firmaPilotes = FirmaPilotes(proyecto)
    End Sub

    Private Sub Opcion1_CheckedChanged(sender As Object, e As EventArgs) Handles Opcion1.CheckedChanged
        SeccionR.Show()
        SeccionR.WindowState = FormWindowState.Maximized
        Form_01_PagPilas.Hide()
    End Sub

    Private Sub ParametrosSismicosToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ParametrosSismicosToolStripMenuItem.Click
        Form_ParametrosSismicosEdificio.Mostrar(proyecto)
    End Sub

    Private Sub MaterialesToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles MaterialesToolStripMenuItem.Click
        PagMateriales.Ec.Text = Math.Round(4700 * Math.Sqrt(Convert.ToDouble(PagMateriales.Fc.Text)), 3)
        PagMateriales.Show()

        'INCLUIR LOS MODELOS CONSTITUTIVOS DE LOS DIFERENTES MATERIALES QUE SE PUEDEN MANEJAR, UNA LISTA CON 21,28,35,42,49,56
        'INCLUIR MODELOS CONSTITUTIVOS DEL ACERO DE REFUERZO

    End Sub

    Private Sub RefuerzoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles RefuerzoToolStripMenuItem.Click
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Clear()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows.Add()
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(0).Cells(0).Value = "No. 2"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(1).Cells(0).Value = "No. 3"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(2).Cells(0).Value = "No. 4"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(3).Cells(0).Value = "No. 5"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(4).Cells(0).Value = "No. 6"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(5).Cells(0).Value = "No. 7"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(6).Cells(0).Value = "No. 8"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(7).Cells(0).Value = "No. 10"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(0).Cells(1).Value = "1/4"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(1).Cells(1).Value = "3/8"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(2).Cells(1).Value = "1/2"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(3).Cells(1).Value = "5/8"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(4).Cells(1).Value = "3/4"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(5).Cells(1).Value = "7/8"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(6).Cells(1).Value = "1"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(7).Cells(1).Value = "1-1/4"
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(0).Cells(2).Value = 6.4
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(1).Cells(2).Value = 9.5
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(2).Cells(2).Value = 12.7
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(3).Cells(2).Value = 15.9
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(4).Cells(2).Value = 19.1
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(5).Cells(2).Value = 22.2
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(6).Cells(2).Value = 25.4
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(7).Cells(2).Value = 32.3
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(0).Cells(3).Value = 32
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(1).Cells(3).Value = 71
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(2).Cells(3).Value = 129
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(3).Cells(3).Value = 199
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(4).Cells(3).Value = 284
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(5).Cells(3).Value = 387
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(6).Cells(3).Value = 510
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(7).Cells(3).Value = 819
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(0).Cells(4).Value = 20
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(1).Cells(4).Value = 30
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(2).Cells(4).Value = 40
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(3).Cells(4).Value = 50
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(4).Cells(4).Value = 60
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(5).Cells(4).Value = 70
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(6).Cells(4).Value = 80
        Form_12_PagPropRefuerzo.PropieadesRefuerzo.Rows(7).Cells(4).Value = 101.3
        Form_12_PagPropRefuerzo.Show()
    End Sub

    Private Sub Button1_Click(sender As Object, e As EventArgs) Handles Boton_Pilas.Click

        Dim Paso As Boolean = False

        If proyecto.Info.Nombre Is Nothing Then
            Dim resultado As DialogResult = MessageBox.Show("No se ha ingresado la información del proyecto. ¿Desea agregarla?", "Advertencia", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)

            If resultado = DialogResult.Yes Then
                PagInfoGeneral.Show()
            Else
                Paso = True

            End If
        End If

        If proyecto.Info.Nombre IsNot Nothing Or Paso = True Then

            Form_01_PagPilas.Show()
            Form_01_PagPilas.WindowState = FormWindowState.Maximized

            Form_01_PagPilas.TabControl2.TabPages(1).Text = "Cargas de Servicio"
            Form_01_PagPilas.Label11.Visible = True
            Form_01_PagPilas.Label12.Visible = True
            Form_01_PagPilas.Dc.Visible = True
            Form_01_PagPilas.GroupBox4.Size = New Size(285, 60)
            Form_01_PagPilas.Op_Seccion.Visible = True
            'Form_01_PagPilas.GroupBox1.Height = 110

            'Form_01_PagPilas.GroupBox1.Location = New Point(10, Form_01_PagPilas.GroupBox4.Top + Form_01_PagPilas.GroupBox4.Height + 10)
            'Form_01_PagPilas.GroupBox2.Location = New Point(10, Form_01_PagPilas.GroupBox1.Top + Form_01_PagPilas.GroupBox1.Height + 10)
            'Form_01_PagPilas.GroupBox6.Location = New Point(10, Form_01_PagPilas.GroupBox2.Top + Form_01_PagPilas.GroupBox2.Height + 10)
            'Form_01_PagPilas.GroupBox6.Visible = True
            Form_01_PagPilas.OpcionPila.Checked = True

            Form_01_PagPilas.Op_Seccion.SelectedIndex = 0
            Form_01_PagPilas.RefuerzoLong.SelectedIndex = 3
            Form_01_PagPilas.RefuerzoTransv.SelectedIndex = 2
        End If

    End Sub

    Private Sub PictureBox6_Click(sender As Object, e As EventArgs) Handles Imag_Pilas.Click
        Form_01_PagPilas.Show()
        Form_01_PagPilas.WindowState = FormWindowState.Maximized

        Form_01_PagPilas.TabControl2.TabPages(1).Text = "Cargas de Servicio"
        Form_01_PagPilas.Label11.Visible = True
        Form_01_PagPilas.Label12.Visible = True
        Form_01_PagPilas.Dc.Visible = True
        Form_01_PagPilas.GroupBox4.Size = New Size(285, 60)
        Form_01_PagPilas.Op_Seccion.Visible = True
        'Form_01_PagPilas.GroupBox1.Height = 110

        'Form_01_PagPilas.GroupBox1.Location = New Point(10, Form_01_PagPilas.GroupBox4.Top + Form_01_PagPilas.GroupBox4.Height + 10)
        'Form_01_PagPilas.GroupBox2.Location = New Point(10, Form_01_PagPilas.GroupBox1.Top + Form_01_PagPilas.GroupBox1.Height + 10)
        'Form_01_PagPilas.GroupBox6.Location = New Point(10, Form_01_PagPilas.GroupBox2.Top + Form_01_PagPilas.GroupBox2.Height + 10)
        'Form_01_PagPilas.GroupBox6.Visible = True
        Form_01_PagPilas.OpcionPila.Checked = True

        Form_01_PagPilas.Op_Seccion.SelectedIndex = 0
        Form_01_PagPilas.RefuerzoLong.SelectedIndex = 3
        Form_01_PagPilas.RefuerzoTransv.SelectedIndex = 2
    End Sub

    Private Sub Button2_Click(sender As Object, e As EventArgs) Handles Boton_Columnas.Click
        Dim Paso As Boolean = False

        If proyecto.Info.Nombre Is Nothing Then
            Dim resultado As DialogResult = MessageBox.Show("No se ha ingresado la información del proyecto. ¿Desea agregarla?", "Advertencia", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)

            If resultado = DialogResult.Yes Then
                PagInfoGeneral.Show()
            Else
                Paso = True

            End If
        End If

        If proyecto.Info.Nombre IsNot Nothing Or Paso = True Then
            Form_02_PagColumnas.Show()
        End If
    End Sub

    Private Sub PictureBox4_Click(sender As Object, e As EventArgs) Handles Imag_Col.Click
        Form_02_PagColumnas.Show()
    End Sub

    Private Sub Button3_Click(sender As Object, e As EventArgs) Handles Boton_Propiedades.Click
        Form1.Show()
    End Sub

    Private Sub Button4_Click(sender As Object, e As EventArgs) Handles Boton_Losas.Click
        Form_03_Losas.Show()
    End Sub

    Private Sub PictureBox5_Click_1(sender As Object, e As EventArgs)
        Form_03_Losas.Show()
    End Sub

    Private Sub Button5_Click(sender As Object, e As EventArgs) Handles Boton_Escaleras.Click
        Form_04_Escaleras.Show()
    End Sub

    Private Sub Button6_Click(sender As Object, e As EventArgs) Handles Boton_MNE.Click
        Form_05_MurosNoEstructurales.Show()
    End Sub

    Private Sub PictureBox7_Click(sender As Object, e As EventArgs)
        Form_04_Escaleras.Show()
    End Sub

    Private Sub PictureBox8_Click(sender As Object, e As EventArgs)
        Form_05_MurosNoEstructurales.Show()
        Form_05_MurosNoEstructurales.WindowState = FormWindowState.Maximized
    End Sub

    Private Sub Button7_Click_1(sender As Object, e As EventArgs) Handles Boton_Muros.Click

        Dim Paso As Boolean = False

        If proyecto.Info.Nombre Is Nothing Then
            Dim resultado As DialogResult = MessageBox.Show("No se ha ingresado la información del proyecto. ¿Desea agregarla?", "Advertencia", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)

            If resultado = DialogResult.Yes Then
                PagInfoGeneral.Show()
            Else
                Paso = True

            End If
        End If

        If proyecto.Info.Nombre IsNot Nothing Or Paso = True Then
            Form_06_PagMuros.Show()
            Form_06_PagMuros.WindowState = FormWindowState.Maximized
        End If

        If proyecto.Elementos.Muros.Lista_Muros.Count > 0 Then
            Form_06_PagMuros.Obtencion_Macroparametros()
        End If

    End Sub

    Private Sub MenuDocumentacion_Click(sender As Object, e As EventArgs) Handles MenuDocumentacion.Click
        Dim frm As New Form_Documentacion()
        frm.Show()
    End Sub

    Private Sub ToolStripMenuItem1_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem1.Click
        Try
            Dim Carpeta As String = My.Computer.FileSystem.CurrentDirectory
            Dim Software As String = Carpeta + "\Manual de Ayuda - ARCO-V.0.1.pdf"
            Process.Start(Software)
        Catch ex As Exception
            MsgBox("No se pudo encontrar el archivo")
        End Try
    End Sub

    Private Sub ToolStripMenuItem2_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem2.Click
        Try
            Dim Carpeta As String = My.Computer.FileSystem.CurrentDirectory
            Dim Software As String = Carpeta + "\ReadMe.pdf"
            Process.Start(Software)
        Catch ex As Exception
            MsgBox("No se pudo encontrar el archivo")
        End Try
    End Sub

    Private Sub ToolStripMenuItem3_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem3.Click
        Licencia.Show()
    End Sub

    Private Sub Form_00_PaginaPrincipal_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ' Agregar ítem "Reporte Completo..." en menú Opciones
        Dim sep As New ToolStripSeparator()
        Dim mnuReporte As New ToolStripMenuItem("Reporte Completo del Proyecto…")
        mnuReporte.BackColor = Color.FromArgb(87, 87, 86)
        mnuReporte.ForeColor = Color.White
        AddHandler mnuReporte.Click, Sub(s, ev) Form_Reporte_Proyecto_Completo.Mostrar(proyecto)
        OpcionesToolStripMenuItem1.DropDownItems.Add(sep)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuReporte)

        ' Agregar ítem "Reporte de Revisión..." en menú Opciones
        Dim mnuReporteRevision As New ToolStripMenuItem("Reporte de Revisión…")
        mnuReporteRevision.BackColor = Color.FromArgb(87, 87, 86)
        mnuReporteRevision.ForeColor = Color.White
        AddHandler mnuReporteRevision.Click, Sub(s, ev) Form_Reporte_Revision.Mostrar(proyecto)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuReporteRevision)

        ' Agregar ítem "Informe Técnico Ejecutivo..." en menú Opciones
        Dim mnuInformeTecnico As New ToolStripMenuItem("Informe Técnico Ejecutivo…")
        mnuInformeTecnico.BackColor = Color.FromArgb(87, 87, 86)
        mnuInformeTecnico.ForeColor = Color.White
        AddHandler mnuInformeTecnico.Click, Sub(s, ev) Form_Informe_Tecnico.Mostrar(proyecto)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuInformeTecnico)

        ' Agregar ítem "Informe Inicial (tablas .xlsx)..." en menú Opciones.
        ' Exporta las 11 tablas de verificación (T11-T28 de la plantilla I001) a Excel,
        ' listas para copiar/pegar al .docx del informe. Lista TODOS los elementos y
        ' los ordena de piso inferior → superior. Ver InformeInicialExcelService.
        Dim mnuInformeInicial As New ToolStripMenuItem("Informe Inicial (tablas .xlsx)…")
        mnuInformeInicial.BackColor = Color.FromArgb(87, 87, 86)
        mnuInformeInicial.ForeColor = Color.White
        AddHandler mnuInformeInicial.Click, Sub(s, ev) Form_Informe_Inicial.Mostrar(proyecto)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuInformeInicial)

        ' Módulo 15 — Relación Viga-Columna (NSR-10 C.21.6.2).
        Dim mnuRVC As New ToolStripMenuItem("Relación Viga-Columna…")
        mnuRVC.BackColor = Color.FromArgb(87, 87, 86)
        mnuRVC.ForeColor = Color.White
        AddHandler mnuRVC.Click, Sub(s, ev) Form_15_RelacionVigaColumna.Mostrar(proyecto)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuRVC)

        ' Análisis de Sección independiente (Módulo 10) — se expone la v2 (Pro).
        ' La v1 (Form_10_AnalisisSeccion) se conserva compilada pero oculta del
        ' menú: sigue accesible por reflexión / código si se necesita revisar
        ' resultados históricos, pero no aparece al usuario.
        Dim sepAS As New ToolStripSeparator()
        Dim mnuAS As New ToolStripMenuItem("Análisis de Sección…")
        mnuAS.BackColor = Color.FromArgb(87, 87, 86)
        mnuAS.ForeColor = Color.White
        AddHandler mnuAS.Click, Sub(s, ev)
                                    Dim f As New Form_10_AnalisisSeccion_V2()
                                    f.Show()
                                End Sub
        OpcionesToolStripMenuItem1.DropDownItems.Add(sepAS)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuAS)

        ' Visualizador de modelo ETABS (.e2k)
        Dim sepE2K As New ToolStripSeparator()
        Dim mnuE2K As New ToolStripMenuItem("Visualizador ETABS (.e2k)…")
        mnuE2K.BackColor = Color.FromArgb(87, 87, 86)
        mnuE2K.ForeColor = Color.White
        AddHandler mnuE2K.Click, AddressOf VisualizadorE2K_Click
        OpcionesToolStripMenuItem1.DropDownItems.Add(sepE2K)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuE2K)

        ' Vista previa de la nueva interfaz (WPF). La pantalla principal
        ' actual queda intacta; esta entrada abre la propuesta en paralelo.
        Dim sepPreview As New ToolStripSeparator()
        Dim mnuPreview As New ToolStripMenuItem("Vista previa nueva interfaz…")
        mnuPreview.BackColor = Color.FromArgb(87, 87, 86)
        mnuPreview.ForeColor = Color.White
        AddHandler mnuPreview.Click, AddressOf VistaPreviaNuevaUI_Click
        OpcionesToolStripMenuItem1.DropDownItems.Add(sepPreview)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuPreview)

        ' Módulo 14 — Pilotes. Primer módulo construido 100% en WPF y con
        ' arquitectura MVVM; prototipo de la futura ARCO 3.0.
        Dim sepPilotes As New ToolStripSeparator()
        Dim mnuPilotes As New ToolStripMenuItem("Pilotes (NUEVO · WPF)…")
        mnuPilotes.BackColor = Color.FromArgb(87, 87, 86)
        mnuPilotes.ForeColor = Color.White
        AddHandler mnuPilotes.Click, AddressOf AbrirModuloPilotes_Click
        OpcionesToolStripMenuItem1.DropDownItems.Add(sepPilotes)
        OpcionesToolStripMenuItem1.DropDownItems.Add(mnuPilotes)

        ' Ícono del botón Muros de Contención (dibujado con GDI+)
        BtnMurosContencion.Image = GenerarIconoMuroContencion(60)
        BtnMurosContencion.ImageAlign = ContentAlignment.MiddleLeft

        ' Ícono del botón MC. Cortina
        BtnMuroCortina.Image = GenerarIconoMuroCortina(60)
        BtnMuroCortina.ImageAlign = ContentAlignment.MiddleLeft

        ' Combinar módulos desde archivo — en menú Archivo antes de Salir
        Dim sepCombinar As New ToolStripSeparator()
        sepCombinar.BackColor = Color.FromArgb(87, 87, 86)
        Dim mnuCombinar As New ToolStripMenuItem("Combinar módulos desde archivo...")
        mnuCombinar.BackColor = Color.FromArgb(87, 87, 86)
        mnuCombinar.ForeColor = Color.White
        AddHandler mnuCombinar.Click, AddressOf CombinarModulos_Click
        Dim idxSalir = ArchivoToolStripMenuItem1.DropDownItems.IndexOf(SalirToolStripMenuItem1)
        If idxSalir >= 0 Then
            ArchivoToolStripMenuItem1.DropDownItems.Insert(idxSalir, mnuCombinar)
            ArchivoToolStripMenuItem1.DropDownItems.Insert(idxSalir, sepCombinar)
        Else
            ArchivoToolStripMenuItem1.DropDownItems.Add(sepCombinar)
            ArchivoToolStripMenuItem1.DropDownItems.Add(mnuCombinar)
        End If
    End Sub

    Private Sub CombinarModulos_Click(sender As Object, e As EventArgs)
        Using frm As New Form_CombinarProyecto()
            frm.ProyectoDestino = proyecto
            If frm.ShowDialog(Me) = DialogResult.OK Then
                SincronizarModulos()
                _hayCambiosPP = True
            End If
        End Using
    End Sub

    ''' <summary>
    ''' Copia los Joints y Frames compartidos a cada módulo justo después del import ETABS.
    ''' Así cada módulo lleva su propia geometría y combinar proyectos no genera
    ''' solapamiento entre módulos.
    ''' </summary>
    Private Sub SnapshotGeometriaModulos()
        Dim j = proyecto.Elementos.Joints
        Dim f = proyecto.Elementos.Frames
        With proyecto.Elementos
            .Pilas.Joints = New List(Of cJoint)(j)
            .Pilas.Frames = New List(Of cFrame)(f)
            .Columnas.Joints = New List(Of cJoint)(j)
            .Columnas.Frames = New List(Of cFrame)(f)
            .Muros.Joints = New List(Of cJoint)(j)
            .Muros.Frames = New List(Of cFrame)(f)
            If .Vigas.Joints.Count = 0 Then
                .Vigas.Joints = New List(Of cJoint)(j)
                .Vigas.Frames = New List(Of cFrame)(f)
            End If
        End With
    End Sub

    ''' <summary>
    ''' Abre la Window WPF que muestra la propuesta de nueva interfaz de
    ''' inicio. No altera la pantalla principal actual. La primera invocación
    ''' crea una <c>System.Windows.Application</c> con ShutdownMode OnExplicitShutdown
    ''' para que al cerrar la Window el resto de la app WinForms no se vea afectada.
    ''' </summary>
    Private Sub VistaPreviaNuevaUI_Click(sender As Object, e As EventArgs)
        Try
            If System.Windows.Application.Current Is Nothing Then
                Dim wpfApp As New System.Windows.Application()
                wpfApp.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
            End If
            Dim win As New Form_00_Home_Preview()
            win.Show()
        Catch ex As Exception
            Logger.Error(ex, "Form_00_PaginaPrincipal.VistaPreviaNuevaUI_Click")
            MessageBox.Show("No se pudo abrir la vista previa: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ''' <summary>
    ''' Abre el módulo 14 — Pilotes (WPF). Primer módulo con MVVM completo;
    ''' prototipo visual de cómo se verá la plataforma al terminar la migración.
    ''' </summary>
    ''' <summary>
    ''' "Abrir proyecto" desde el módulo de Pilotes: Open() cierra la ventana de
    ''' pilotes (preguntando si hay cambios) y carga el .esm; luego se vuelve a
    ''' abrir el módulo, ya con el proyecto nuevo (o el mismo si se canceló).
    ''' </summary>
    Private Sub AbrirProyectoDesdePilotes()
        Open()
        AbrirModuloPilotes_Click(Me, EventArgs.Empty)
    End Sub

    Private Sub AbrirModuloPilotes_Click(sender As Object, e As EventArgs)
        Try
            If System.Windows.Application.Current Is Nothing Then
                Dim wpfApp As New System.Windows.Application()
                wpfApp.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
            End If
            ' Una sola ventana por proyecto: si ya está abierta, traerla al frente.
            If _ventanaPilotes IsNot Nothing Then
                If _ventanaPilotes.WindowState = System.Windows.WindowState.Minimized Then
                    _ventanaPilotes.WindowState = System.Windows.WindowState.Normal
                End If
                _ventanaPilotes.Activate()
                Return
            End If
            If _firmaPilotes Is Nothing Then FijarFirmaPilotes()

            Dim wnd As New PiloteOverviewWindow(proyecto)
            _ventanaPilotes = wnd
            ' Menú Archivo del módulo: usa los mismos caminos que esta página
            ' (ruta del proyecto, aviso de cambios, firma de pilotes).
            wnd.AccionGuardar = Sub() GuardarToolStripMenuItem1_Click(Me, EventArgs.Empty)
            wnd.AccionGuardarComo = Sub() SaveAs(proyecto)
            wnd.AccionAbrirProyecto = AddressOf AbrirProyectoDesdePilotes
            AddHandler wnd.Closed, Sub()
                                       RegistrarCambiosPilotes()
                                       If _ventanaPilotes Is wnd Then _ventanaPilotes = Nothing
                                   End Sub
            ' Interop WinForms↔WPF: cuando una ventana WPF se abre vía Show()
            ' desde la app WinForms, los mensajes de teclado los sigue tomando
            ' el bucle de mensajes de Forms y NO llegan a los controles WPF
            ' (los TextBox reciben foco pero las teclas no entran). Esta llamada
            ' engancha el message hook que enruta el input del teclado a WPF.
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(wnd)
            wnd.Show()
        Catch ex As Exception
            Logger.Error(ex, "Form_00_PaginaPrincipal.AbrirModuloPilotes_Click")
            MessageBox.Show("No se pudo abrir el módulo de pilotes: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub VisualizadorE2K_Click(sender As Object, e As EventArgs)
        Dim ofd As New OpenFileDialog() With {
            .Filter = "Modelo ETABS (*.e2k)|*.e2k|Todos los archivos (*.*)|*.*",
            .Title = "Abrir modelo ETABS (.e2k)"
        }
        If ofd.ShowDialog() <> DialogResult.OK Then Return
        Try
            Cursor = Cursors.WaitCursor
            Dim model = E2kParser.Parse(ofd.FileName)
            Cursor = Cursors.Default
            If model.Points.Count = 0 AndAlso model.Lines.Count = 0 Then
                MessageBox.Show("No se encontraron elementos en el archivo. Verifique que sea un modelo ETABS válido.",
                                "Advertencia", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If
            If System.Windows.Application.Current Is Nothing Then
                Dim app As New System.Windows.Application()
                app.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
            End If
            Dim win As New Form_VisualizadorE2K_WPF(model)
            win.Show()
        Catch ex As Exception
            Cursor = Cursors.Default
            Logger.Error(ex, "Form_00_PaginaPrincipal.VisualizadorE2K_Click")
            MessageBox.Show("Error al abrir el modelo: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub AbrirProyectoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles AbrirProyectoToolStripMenuItem.Click
        Open()
    End Sub
    ''' <summary>
    ''' Abre un .esm. La deserialización (BinaryFormatter) puede tardar más de
    ''' 60 s para proyectos grandes (160+ MB); por eso corre en Task.Run con una
    ''' ventana modal "Cargando…". Si no se moviera a background, el hilo UI
    ''' quedaría bloqueado y Windows activaría el MDA ContextSwitchDeadlock.
    ''' </summary>
    Public Async Sub Open()
        ' La ventana de pilotes guarda una referencia al proyecto actual: si
        ' siguiera abierta tras abrir otro .esm, editaría el proyecto anterior.
        If _ventanaPilotes IsNot Nothing Then
            RegistrarCambiosPilotes()
            If _hayCambiosPP Then
                Dim r = MessageBox.Show(
                    "El proyecto actual tiene cambios sin guardar (incluye el módulo de Pilotes)." & vbCrLf &
                    "¿Guardar antes de abrir otro proyecto?",
                    "Abrir proyecto", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning)
                If r = DialogResult.Cancel Then Return
                If r = DialogResult.Yes Then GuardarToolStripMenuItem1_Click(Me, EventArgs.Empty)
            End If
            _ventanaPilotes.Close()
            _ventanaPilotes = Nothing
        End If

        Dim dlg As New OpenFileDialog With {.Filter = "Archivo|*.esm", .Title = "Abrir Archivo"}
        If dlg.ShowDialog() <> DialogResult.OK Then Return

        Dim splash As Form = Nothing
        Try
            splash = CrearSplash("Abriendo proyecto…", "Leyendo " & Path.GetFileName(dlg.FileName))
            splash.Show(Me)
            Application.DoEvents()   ' que WPF/WinForms pinten el splash antes de empezar

            Dim ruta = dlg.FileName
            proyecto = Await Task.Run(Function() Funciones_Programa.DeSerializar(Of Proyecto)(ruta))
            proyecto.Ruta = ruta
            FijarFirmaPilotes()

            Dim eraAntiguo As Boolean = (proyecto.VersionFormato < Proyecto.VersionActual)
            If eraAntiguo Then
                proyecto.VersionFormato = Proyecto.VersionActual
                _hayCambiosPP = True
            Else
                _hayCambiosPP = False
            End If

            SincronizarModulos()

            Dim nombreProyecto As String = If(Not String.IsNullOrWhiteSpace(proyecto.Info?.Nombre),
                                              proyecto.Info.Nombre,
                                              IO.Path.GetFileNameWithoutExtension(ruta))
            Me.Text = "ARCO 2.0 — " & nombreProyecto

            splash.Close() : splash = Nothing

            If eraAntiguo Then
                MessageBox.Show(
                    "Proyecto abierto correctamente." & vbCrLf & vbCrLf &
                    "Este archivo fue guardado con una versión anterior de ARCO." & vbCrLf &
                    "Guarde el proyecto ahora (Archivo > Guardar) para actualizar su" & vbCrLf &
                    "formato y garantizar compatibilidad total con todas las funciones.",
                    "Formato desactualizado — se recomienda guardar",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Else
                MessageBox.Show("Proyecto abierto correctamente.", "Abrir",
                                MessageBoxButtons.OK, MessageBoxIcon.Information)
            End If
        Catch ex As Exception
            Logger.Critical(ex, "Form_00_PaginaPrincipal.Open",
                            "No se pudo abrir el proyecto. El archivo puede estar dañado o ser de una versión incompatible.")
            MessageBox.Show("No se pudo abrir el archivo. Puede estar dañado o ser de una versión incompatible.",
                            "Error al abrir", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            If splash IsNot Nothing Then splash.Close()
        End Try
    End Sub

    ''' <summary>
    ''' Splash modal (Form sin bordes) con título, subtexto y barra de progreso
    ''' indeterminada. Vive mientras se ejecuta una tarea pesada en background
    ''' para que el hilo UI siga bombeando mensajes y no dispare el MDA
    ''' ContextSwitchDeadlock. El caller usa Show() + Close() (no ShowDialog).
    ''' </summary>
    Private Function CrearSplash(titulo As String, subtitulo As String) As Form
        Dim f As New Form With {
            .FormBorderStyle = FormBorderStyle.FixedToolWindow,
            .StartPosition = FormStartPosition.CenterParent,
            .ClientSize = New Size(420, 120),
            .BackColor = Color.White,
            .Text = "ARCO",
            .ShowInTaskbar = False,
            .ControlBox = False,
            .MaximizeBox = False, .MinimizeBox = False
        }
        Dim lblTit As New Label With {
            .Text = titulo,
            .Location = New Point(18, 18),
            .Size = New Size(384, 26),
            .Font = New Font("Segoe UI Semibold", 12),
            .TextAlign = ContentAlignment.MiddleLeft
        }
        Dim lblSub As New Label With {
            .Text = subtitulo,
            .Location = New Point(18, 44),
            .Size = New Size(384, 22),
            .Font = New Font("Segoe UI", 9),
            .ForeColor = Color.Gray,
            .TextAlign = ContentAlignment.MiddleLeft,
            .AutoEllipsis = True
        }
        Dim pb As New ProgressBar With {
            .Style = ProgressBarStyle.Marquee,
            .MarqueeAnimationSpeed = 30,
            .Location = New Point(18, 78),
            .Size = New Size(384, 20)
        }
        f.Controls.Add(lblTit)
        f.Controls.Add(lblSub)
        f.Controls.Add(pb)
        Return f
    End Function

    ''' <summary>
    ''' Marca que hay cambios sin guardar. Llamar desde cualquier módulo al modificar datos.
    ''' </summary>
    Public Sub MarcarCambios()
        _hayCambiosPP = True
    End Sub

    ''' <summary>
    ''' Actualiza la referencia Proyecto en todos los módulos y recarga su UI.
    ''' Se llama tras abrir o guardar un proyecto desde la página principal.
    ''' </summary>
    Public Sub SincronizarModulos()
        ' ── Actualizar referencias ────────────────────────────────────────────
        Form_02_PagColumnas.Proyecto = proyecto
        Form_01_PagPilas.Proyecto    = proyecto
        Form_06_PagMuros.proyecto    = proyecto
        Form_07_Pag_Zapatas.Proyecto = proyecto
        Form_09_Vigas.Proyecto       = proyecto
        Form_11_Nervios.Proyecto     = proyecto

        ' ── Recargar UI de todos los módulos ─────────────────────────────────
        Form_02_PagColumnas.RefrescarDesdeProyecto()
        Form_01_PagPilas.RefrescarDesdeProyecto()
        Form_06_PagMuros.RefrescarDesdeProyecto()
        Form_07_Pag_Zapatas.RefrescarDesdeProyecto()
        Form_09_Vigas.RefrescarDesdeProyecto()
        Form_11_Nervios.RefrescarDesdeProyecto()
    End Sub

    Private Sub InformaciónDeProyectoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles InformaciónDeProyectoToolStripMenuItem.Click
        If proyecto.Info.Year = 0 Then
            PagInfoGeneral.C_YearBuilding.Text = "2025"
        Else
            PagInfoGeneral.C_YearBuilding.Text = proyecto.Info.Year
        End If

        PagInfoGeneral.C_DM.Text = proyecto.ParametrosSismicos.NDE.ToString()
        PagInfoGeneral.T_NameProjet.Text = If(proyecto.Info.Nombre, "")
        PagInfoGeneral.T_Direction.Text = If(proyecto.Info.Direccion, "")
        PagInfoGeneral.T_Department.Text = If(proyecto.Info.Departamento, "")
        PagInfoGeneral.T_City.Text = If(proyecto.Info.Ciudad, "")
        PagInfoGeneral.T_Propietario.Text = If(proyecto.Info.Propietario, "")
        PagInfoGeneral.T_Disenador.Text = If(proyecto.Info.Designer, "")
        If proyecto.Info.Area > 0 Then PagInfoGeneral.T_AreaPlanta.Text = proyecto.Info.Area.ToString()
        PagInfoGeneral.C_SE.Text = DirectorioSistemaEstructural.dSistemaEstructural(proyecto.Info.SistemaEstructural).NameSistema
        PagInfoGeneral.C_GU.Text = proyecto.Info.GrupoUso.ToString()
        PagInfoGeneral.C_TS.Text = proyecto.Info.TipoSuelo.ToString()

        Dim nombreResp As String = DirectorioResponsables.dResponsables(proyecto.Info.Persona_Responsable).NombreCompleto
        If PagInfoGeneral.C_Responsable.Items.Contains(nombreResp) Then
            PagInfoGeneral.C_Responsable.SelectedItem = nombreResp
        Else
            PagInfoGeneral.C_Responsable.Items.Add(nombreResp)
            PagInfoGeneral.C_Responsable.SelectedItem = nombreResp
        End If

        PagInfoGeneral.Show()

    End Sub

    Private Sub ModeloElasticoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ModeloElasticoToolStripMenuItem.Click

        Dim OpenFileDialog As New OpenFileDialog
        Dim openFD As New OpenFileDialog()
        With openFD
            .Title = "Seleccionar archivos"
            .Filter = "Archivos Excel(*.xls;*.xlsx)|*.xls;*xlsx|Todos los archivos(*.*)|*.*"
            .Multiselect = False

            If .ShowDialog = Windows.Forms.DialogResult.OK Then
                Try
                    Dim path As String = .FileName

                    Me.Cursor = Cursors.WaitCursor

                    Dim Ds As New DataSet
                    Dim stConexion As String = ("Provider=Microsoft.ACE.OLEDB.12.0;Data Source=" & (path & ";Extended Properties='Excel 12.0 Xml;HDR=YES;IMEX=1;';"))
                    Dim cnConex As New OleDbConnection(stConexion)
                    cnConex.Open()

                    Dim Cmd As New OleDbCommand("Select * From [Story Drifts$]")
                    Cmd.Connection = cnConex

                    Dim Da As New OleDbDataAdapter(Cmd)
                    Dim Dt As New DataTable

                    Da.Fill(Ds)
                    Dt = Ds.Tables(0)

                    For Each row As DataRow In Dt.Rows
                        If Not IsDBNull(row(0)) AndAlso row(0).ToString() <> "Story" Then
                            Dim comb As String = row(1).ToString()
                            comb = comb.Substring(0, comb.Length - 4)
                            If comb.Contains("X") And proyecto.ParametrosSismicos.Combinacion_SismoX = Nothing Then
                                proyecto.ParametrosSismicos.Combinacion_SismoX = comb
                            ElseIf comb.Contains("Y") And proyecto.ParametrosSismicos.Combinacion_SismoY = Nothing Then
                                proyecto.ParametrosSismicos.Combinacion_SismoY = comb
                            End If

                            Dim piso_ As New cPiso
                            piso_.Nombre = row(0).ToString()
                            piso_.CoorZ = Convert.ToSingle(row(7))

                            Dim Deriva_ As New cDeriva
                            Deriva_.Piso = piso_
                            Deriva_.Deriva = Convert.ToSingle(row(3))

                            If comb.Contains("X") And row(2) = "X" Then
                                If Not proyecto.ResultadosGlobales.DerivasX.Any(Function(p) p.Piso.Nombre = piso_.Nombre) Then
                                    proyecto.ResultadosGlobales.DerivasX.Add(Deriva_)
                                End If
                            ElseIf comb.Contains("Y") And row(2) = "Y" Then
                                If Not proyecto.ResultadosGlobales.DerivasY.Any(Function(p) p.Piso.Nombre = piso_.Nombre) Then
                                    proyecto.ResultadosGlobales.DerivasY.Add(Deriva_)
                                End If
                            End If
                        End If
                    Next

                    cnConex.Close()
                Catch ex As Exception
                    MsgBox(ex.Message, MsgBoxStyle.Critical, "Error")
                Finally
                    Dim resultado As DialogResult = MessageBox.Show("Datos de deriva de modelo elástico cargados con éxito. ¿Desea visualizarlos?", "Advertencia", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)

                    If resultado = DialogResult.Yes Then
                        Form_Derivas.Tabla_Derivas.Rows.Clear()
                        Form_Derivas.Tabla_Derivas.Columns.Clear()

                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_01", "Piso")
                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_02", "Deriva X (%)")
                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_03", "Deriva Y (%)")
                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_04", "Altura (m)")

                        Dim valores_X_Der_X As New List(Of Single)
                        Dim valores_X_Der_Y As New List(Of Single)
                        Dim valores_Y As New List(Of Single)

                        For i = 0 To proyecto.ResultadosGlobales.DerivasX.Count - 1
                            Form_Derivas.Tabla_Derivas.Rows.Add(proyecto.ResultadosGlobales.DerivasX(i).Piso.Nombre,
                                                                Math.Round(proyecto.ResultadosGlobales.DerivasX(i).Deriva * 100, 2),
                                                                Math.Round(proyecto.ResultadosGlobales.DerivasY(i).Deriva * 100, 2),
                                                                Math.Round(proyecto.ResultadosGlobales.DerivasX(i).Piso.CoorZ, 2))

                            valores_X_Der_X.Add(proyecto.ResultadosGlobales.DerivasX(i).Deriva * 100)
                            valores_X_Der_Y.Add(proyecto.ResultadosGlobales.DerivasY(i).Deriva * 100)
                            valores_Y.Add(proyecto.ResultadosGlobales.DerivasX(i).Piso.CoorZ)
                        Next
                        Form_Derivas.Tabla_Derivas.RowHeadersVisible = False

                        valores_X_Der_X.Add(0)
                        valores_X_Der_Y.Add(0)
                        valores_Y.Add(0)

                        Form_Derivas.Grafico_Derivas.Series.Clear()
                        Form_Derivas.Grafico_Derivas.Series.Add("Deriva X")
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").Points.DataBindXY(valores_X_Der_X, valores_Y)
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").ChartType = SeriesChartType.Spline
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").Color = Color.Green
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").BorderWidth = 2
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").MarkerStyle = MarkerStyle.Circle
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").MarkerSize = 8

                        Form_Derivas.Grafico_Derivas.Series.Add("Deriva Y")
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").Points.DataBindXY(valores_X_Der_Y, valores_Y)
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").ChartType = SeriesChartType.Spline
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").Color = Color.OrangeRed
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").BorderWidth = 2
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").MarkerStyle = MarkerStyle.Diamond
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").MarkerSize = 8

                        Form_Derivas.Grafico_Derivas.Update()

                        Form_Derivas.Show()

                    End If

                    Me.Cursor = Cursors.Arrow

                End Try

            End If
        End With

    End Sub

    Private Sub ModeloAgrietadoToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ModeloAgrietadoToolStripMenuItem.Click
        Dim OpenFileDialog As New OpenFileDialog
        Dim openFD As New OpenFileDialog()
        With openFD
            .Title = "Seleccionar archivos"
            .Filter = "Archivos Excel(*.xls;*.xlsx)|*.xls;*xlsx|Todos los archivos(*.*)|*.*"
            .Multiselect = False

            If .ShowDialog = Windows.Forms.DialogResult.OK Then
                Try
                    Dim path As String = .FileName

                    Me.Cursor = Cursors.WaitCursor

                    Dim Ds As New DataSet
                    Dim stConexion As String = ("Provider=Microsoft.ACE.OLEDB.12.0;Data Source=" & (path & ";Extended Properties='Excel 12.0 Xml;HDR=YES;IMEX=1;';"))
                    Dim cnConex As New OleDbConnection(stConexion)
                    cnConex.Open()

                    Dim Cmd As New OleDbCommand("Select * From [Story Drifts$]")
                    Cmd.Connection = cnConex

                    Dim Da As New OleDbDataAdapter(Cmd)
                    Dim Dt As New DataTable

                    Da.Fill(Ds)
                    Dt = Ds.Tables(0)

                    For Each row As DataRow In Dt.Rows
                        If Not IsDBNull(row(0)) AndAlso row(0).ToString() <> "Story" Then
                            Dim comb As String = row(1).ToString()
                            comb = comb.Substring(0, comb.Length - 4)
                            If comb.Contains("X") And proyecto.ParametrosSismicos.Combinacion_SismoX = Nothing Then
                                proyecto.ParametrosSismicos.Combinacion_SismoX = comb
                            ElseIf comb.Contains("Y") And proyecto.ParametrosSismicos.Combinacion_SismoY = Nothing Then
                                proyecto.ParametrosSismicos.Combinacion_SismoY = comb
                            End If

                            Dim piso_ As New cPiso
                            piso_.Nombre = row(0).ToString()
                            piso_.CoorZ = Convert.ToSingle(row(7))

                            Dim Deriva_ As New cDeriva
                            Deriva_.Piso = piso_
                            Deriva_.Deriva = Convert.ToSingle(row(3))

                            If comb.Contains("X") And row(2) = "X" Then
                                If Not proyecto.ResultadosGlobales.DerivaCrX.Any(Function(p) p.Piso.Nombre = piso_.Nombre) Then
                                    proyecto.ResultadosGlobales.DerivaCrX.Add(Deriva_)
                                End If
                            ElseIf comb.Contains("Y") And row(2) = "Y" Then
                                If Not proyecto.ResultadosGlobales.DerivaCrY.Any(Function(p) p.Piso.Nombre = piso_.Nombre) Then
                                    proyecto.ResultadosGlobales.DerivaCrY.Add(Deriva_)
                                End If
                            End If
                        End If
                    Next

                    cnConex.Close()
                Catch ex As Exception
                    MsgBox(ex.Message, MsgBoxStyle.Critical, "Error")
                Finally

                    Dim resultado As DialogResult = MessageBox.Show("Datos de deriva de modelo fisurado cargados con éxito. ¿Desea visualizarlos?", "Advertencia", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)

                    If resultado = DialogResult.Yes Then

                        Form_Derivas.Tabla_Derivas.Rows.Clear()
                        Form_Derivas.Tabla_Derivas.Columns.Clear()

                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_01", "Piso")
                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_02", "Deriva X (%)")
                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_03", "Deriva Y (%)")
                        Form_Derivas.Tabla_Derivas.Columns.Add("Col_04", "Altura (m)")

                        Dim valores_X_Der_X As New List(Of Single)
                        Dim valores_X_Der_Y As New List(Of Single)
                        Dim valores_Y As New List(Of Single)

                        For i = 0 To proyecto.ResultadosGlobales.DerivaCrX.Count - 1
                            Form_Derivas.Tabla_Derivas.Rows.Add(proyecto.ResultadosGlobales.DerivaCrX(i).Piso.Nombre,
                                                                Math.Round(proyecto.ResultadosGlobales.DerivaCrX(i).Deriva * 100, 2),
                                                                Math.Round(proyecto.ResultadosGlobales.DerivaCrY(i).Deriva * 100, 2),
                                                                Math.Round(proyecto.ResultadosGlobales.DerivaCrX(i).Piso.CoorZ, 2))

                            valores_X_Der_X.Add(proyecto.ResultadosGlobales.DerivaCrX(i).Deriva * 100)
                            valores_X_Der_Y.Add(proyecto.ResultadosGlobales.DerivaCrY(i).Deriva * 100)
                            valores_Y.Add(proyecto.ResultadosGlobales.DerivaCrX(i).Piso.CoorZ)
                        Next
                        Form_Derivas.Tabla_Derivas.RowHeadersVisible = False

                        valores_X_Der_X.Add(0)
                        valores_X_Der_Y.Add(0)
                        valores_Y.Add(0)

                        Form_Derivas.Grafico_Derivas.Series.Clear()
                        Form_Derivas.Grafico_Derivas.Series.Add("Deriva X")
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").Points.DataBindXY(valores_X_Der_X, valores_Y)
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").ChartType = SeriesChartType.Spline
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").Color = Color.Green
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").BorderWidth = 2
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").MarkerStyle = MarkerStyle.Circle
                        Form_Derivas.Grafico_Derivas.Series("Deriva X").MarkerSize = 8

                        Form_Derivas.Grafico_Derivas.Series.Add("Deriva Y")
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").Points.DataBindXY(valores_X_Der_Y, valores_Y)
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").ChartType = SeriesChartType.Spline
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").Color = Color.OrangeRed
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").BorderWidth = 2
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").MarkerStyle = MarkerStyle.Diamond
                        Form_Derivas.Grafico_Derivas.Series("Deriva Y").MarkerSize = 8

                        Form_Derivas.Grafico_Derivas.Update()

                        Form_Derivas.Show()

                    End If

                    Me.Cursor = Cursors.Arrow

                End Try


            End If
        End With
    End Sub

    Private Sub GuardarComoToolStripMenuItem1_Click(sender As Object, e As EventArgs) Handles GuardarComoToolStripMenuItem1.Click
        SaveAs(proyecto)
    End Sub

    Private Sub SaveAs(ByVal Objeto As Object)
        Dim dlg As New SaveFileDialog
        dlg.Filter = "Archivo|*.esm"
        dlg.Title = "Guardar Archivo"
        dlg.FileName = "RevisiónMuros_Proyecto - " & If(proyecto.Info?.Nombre, "ARCO")
        If dlg.ShowDialog() <> DialogResult.OK Then Return
        Try
            proyecto.Ruta = Path.GetFullPath(dlg.FileName)
            Funciones_Programa.Serializar(dlg.FileName, Objeto)
            _hayCambiosPP = False
            FijarFirmaPilotes()
            MessageBox.Show("El archivo se guardó correctamente.", "Guardar Como",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            Logger.Critical(ex, "Form_00_PaginaPrincipal.SaveAs",
                            "No se pudo guardar el proyecto. Verifique que tenga permisos de escritura en la carpeta seleccionada.")
            MessageBox.Show("Error al guardar el archivo: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub GuardarToolStripMenuItem1_Click(sender As Object, e As EventArgs) Handles GuardarToolStripMenuItem1.Click
        If String.IsNullOrEmpty(proyecto.Ruta) Then
            SaveAs(proyecto)
            Return
        End If
        Try
            Funciones_Programa.Serializar(proyecto.Ruta, proyecto)
            _hayCambiosPP = False
            FijarFirmaPilotes()
            MessageBox.Show("El archivo se guardó correctamente.", "Guardar",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            Logger.Critical(ex, "Form_00_PaginaPrincipal.GuardarToolStripMenuItem1_Click",
                            "No se pudo guardar el proyecto. El archivo puede estar en uso o no hay permisos de escritura.")
            MessageBox.Show("Error al guardar el archivo: " & ex.Message, "Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub Form_00_PaginaPrincipal_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
        RegistrarCambiosPilotes()
        If Not _hayCambiosPP Then Return
        Dim r = MessageBox.Show("Hay cambios sin guardar. ¿Guardar antes de cerrar?",
                                "Cerrar", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning)
        If r = DialogResult.Yes Then GuardarToolStripMenuItem1_Click(sender, e)
        If r = DialogResult.Cancel Then e.Cancel = True
    End Sub

    Public ResultadosGlobales As New Dictionary(Of String, DataTable)

    Private Sub ImportarToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles ImportarToolStripMenuItem.Click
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
                    proyecto.TablasEtabs.TablaOEJoints = LeerHojaExcel(path, "Objects and Elements - Joints")
                    proyecto.TablasEtabs.TablaOEFrames = LeerHojaExcel(path, "Objects and Elements - Frames")
                    proyecto.TablasEtabs.TablaOEShells = LeerHojaExcel(path, "Objects and Elements - Shells")
                    proyecto.TablasEtabs.TablaStoryDrifts = LeerHojaExcel(path, "Story Drifts")

                    MsgBox("Importación completada correctamente.", MsgBoxStyle.Information)

                    proyecto.Elementos.Joints = DataTableToJoints(proyecto.TablasEtabs.TablaOEJoints)
                    proyecto.Elementos.Frames = DataTableToFrames(proyecto.TablasEtabs.TablaOEFrames)
                    SnapshotGeometriaModulos()

                Catch ex As Exception
                    MsgBox("Error al importar: " & ex.Message, MsgBoxStyle.Critical)
                Finally
                    Me.Cursor = Cursors.Arrow
                End Try
            End If
        End With

    End Sub

    Private Sub Button1_Click_1(sender As Object, e As EventArgs) Handles Button1.Click

        Form_07_Pag_Zapatas.Show()
        Form_07_Pag_Zapatas.WindowState = FormWindowState.Maximized

    End Sub

    Private Sub Button2_Click_1(sender As Object, e As EventArgs) Handles Button2.Click
        Dim form As New Form_08_VigasFundacion()
        form.Proyecto = proyecto
        form.Show(Me)
        form.WindowState = FormWindowState.Maximized
    End Sub

    Private Sub Button3_Click_1(sender As Object, e As EventArgs) Handles Button3.Click
        Form_09_Vigas.Show()
        Form_09_Vigas.WindowState = FormWindowState.Maximized
    End Sub

    Private Sub BtnNervios_Click(sender As Object, e As EventArgs) Handles BtnNervios.Click
        Form_11_Nervios.Proyecto = proyecto
        Form_11_Nervios.Show()
        Form_11_Nervios.WindowState = FormWindowState.Maximized
    End Sub

    ''' <summary>
    ''' Módulo 12 — Muros de Contención. Es un flujo independiente del edificio
    ''' (no recibe el Proyecto .esm): abre su propio form con un muro default y
    ''' el usuario gestiona Nuevo / Abrir / Guardar en archivos .esm (misma
    ''' extensión que el proyecto edificio, pero el contenido es un MuroContencion).
    ''' </summary>
    Private Sub BtnMurosContencion_Click(sender As Object, e As EventArgs) Handles BtnMurosContencion.Click
        Form_12_MuroContencion.Mostrar()
    End Sub

    ''' <summary>
    ''' Módulo 13 — MC. Cortina (pantalla apoyada en altura). Flujo independiente,
    ''' igual que M. Contención: cada archivo .esm es un muro cortina.
    ''' </summary>
    Private Sub BtnMuroCortina_Click(sender As Object, e As EventArgs) Handles BtnMuroCortina.Click
        Form_13_MuroCortina.Mostrar()
    End Sub

    ''' <summary>
    ''' Dibuja un ícono para el botón de Muros de Contención: silueta de un muro
    ''' cantilever simple (zapata + vástago trapezoidal + hatching del suelo).
    ''' Se dibuja en memoria con GDI+ para no agregar un recurso al proyecto.
    ''' </summary>
    Private Function GenerarIconoMuroContencion(size As Integer) As Image
        Dim bmp As New Bitmap(size, size)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            g.Clear(Color.FromArgb(224, 224, 224))

            ' Factor de escala según el size
            Dim s As Single = size / 60.0F

            ' Hatching del suelo detrás del muro (lado del relleno)
            Using hb As New Drawing2D.HatchBrush(
                Drawing2D.HatchStyle.ForwardDiagonal,
                Color.FromArgb(185, 155, 95),
                Color.FromArgb(245, 232, 196))
                Dim ptsSuelo As PointF() = {
                    New PointF(35 * s, 10 * s),
                    New PointF(56 * s, 10 * s),
                    New PointF(56 * s, 48 * s),
                    New PointF(35 * s, 48 * s)
                }
                g.FillPolygon(hb, ptsSuelo)
            End Using

            ' Zapata (losa inferior)
            Using b As New SolidBrush(Color.FromArgb(90, 90, 100)),
                  p As New Pen(Color.FromArgb(40, 40, 50), 1.5F * s)
                Dim rectZap As New Rectangle(CInt(5 * s), CInt(44 * s),
                                              CInt(50 * s), CInt(8 * s))
                g.FillRectangle(b, rectZap)
                g.DrawRectangle(p, rectZap)

                ' Vástago trapezoidal (cara trasera recta en la derecha, frontal inclinada)
                Dim ptsVast As PointF() = {
                    New PointF(25 * s, 44 * s),
                    New PointF(35 * s, 44 * s),
                    New PointF(35 * s, 10 * s),
                    New PointF(31 * s, 10 * s)
                }
                g.FillPolygon(b, ptsVast)
                g.DrawPolygon(p, ptsVast)
            End Using

            ' Línea nivel de terreno (NT) punteada
            Using pNT As New Pen(Color.FromArgb(130, 100, 50), 1 * s)
                pNT.DashPattern = New Single() {3, 2}
                g.DrawLine(pNT, 2 * s, 44 * s, 25 * s, 44 * s)
            End Using
        End Using
        Return bmp
    End Function

    ''' <summary>
    ''' Ícono del módulo MC. Cortina: pantalla vertical con apoyo simple arriba
    ''' (triangulito) y empotrado abajo (hatch), hatching del suelo lateral.
    ''' </summary>
    Private Function GenerarIconoMuroCortina(size As Integer) As Image
        Dim bmp As New Bitmap(size, size)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            g.Clear(Color.FromArgb(224, 224, 224))

            Dim s As Single = size / 60.0F

            ' Hatching del suelo del lado derecho (relleno)
            Using hb As New Drawing2D.HatchBrush(
                Drawing2D.HatchStyle.ForwardDiagonal,
                Color.FromArgb(185, 155, 95),
                Color.FromArgb(245, 232, 196))
                Dim ptos As PointF() = {
                    New PointF(32 * s, 8 * s),
                    New PointF(56 * s, 8 * s),
                    New PointF(56 * s, 52 * s),
                    New PointF(32 * s, 52 * s)
                }
                g.FillPolygon(hb, ptos)
            End Using

            ' Pantalla vertical (muro delgado)
            Using b As New SolidBrush(Color.FromArgb(90, 90, 100)),
                  p As New Pen(Color.FromArgb(40, 40, 50), 1.5F * s)
                Dim rect As New Rectangle(CInt(26 * s), CInt(10 * s),
                                           CInt(6 * s), CInt(42 * s))
                g.FillRectangle(b, rect)
                g.DrawRectangle(p, rect)
            End Using

            ' Apoyo simple ARRIBA (triangulito del lado libre, izquierdo)
            Using b As New SolidBrush(Color.FromArgb(40, 40, 50))
                Dim tri As PointF() = {
                    New PointF(26 * s, 12 * s),
                    New PointF(20 * s, 8 * s),
                    New PointF(20 * s, 16 * s)
                }
                g.FillPolygon(b, tri)
            End Using

            ' Apoyo empotrado ABAJO (hatch bajo el muro)
            Using hb As New Drawing2D.HatchBrush(
                Drawing2D.HatchStyle.BackwardDiagonal,
                Color.FromArgb(70, 70, 80),
                Color.FromArgb(220, 220, 220))
                Dim rect As New Rectangle(CInt(14 * s), CInt(52 * s),
                                           CInt(24 * s), CInt(6 * s))
                g.FillRectangle(hb, rect)
                Using pen As New Pen(Color.FromArgb(40, 40, 50), 1 * s)
                    g.DrawRectangle(pen, rect)
                End Using
            End Using
        End Using
        Return bmp
    End Function
End Class
