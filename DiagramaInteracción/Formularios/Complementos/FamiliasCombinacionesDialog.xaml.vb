Imports System.Collections.ObjectModel
Imports System.Windows
Imports System.Windows.Controls

''' <summary>
''' Clasificación de las combinaciones en las cinco familias de cimentación
''' profunda, en una sola tabla. Lo comparten Pilas (01, WinForms) y Pilotes
''' (14, WPF). Reemplaza las cinco ventanas seguidas de Pilas y la lista única
''' de Pilotes. Abrir con <see cref="Pedir"/>.
''' </summary>
Partial Public Class FamiliasCombinacionesDialog
    Inherits Window

    Private ReadOnly _filas As New ObservableCollection(Of FilaFamilias)
    Private ReadOnly _otra As FamiliasCombinaciones

    ''' <summary>Clasificación confirmada (Nothing si se canceló).</summary>
    Public Property Resultado As FamiliasCombinaciones

    Public Sub New(combos As IEnumerable(Of String), actuales As FamiliasCombinaciones,
                   Optional otra As FamiliasCombinaciones = Nothing, Optional nombreOtra As String = "")
        InitializeComponent()
        For Each c In If(combos, Enumerable.Empty(Of String)()).Distinct(StringComparer.OrdinalIgnoreCase)
            Dim f As New FilaFamilias With {.Nombre = c}
            AddHandler f.PropertyChanged, Sub() Refrescar()
            _filas.Add(f)
        Next
        Grilla.ItemsSource = _filas

        _otra = otra
        If otra IsNot Nothing AndAlso Not otra.EstaVacia() Then
            BtnOtra.Content = $"Traer de {nombreOtra}"
            BtnOtra.ToolTip = $"Copia la clasificación hecha en el módulo de {nombreOtra} (por nombre de combinación)."
            BtnOtra.Visibility = Visibility.Visible
        End If

        ' Primera vez: arranca con la propuesta por nombre para validarla.
        If actuales Is Nothing OrElse actuales.EstaVacia() Then
            Cargar(CombinacionesFamiliasService.ProponerTodas(_filas.Select(Function(f) f.Nombre)))
        Else
            Cargar(actuales)
        End If
    End Sub

    ''' <summary>
    ''' Muestra el diálogo. <paramref name="dueno"/> puede ser un Form, una Window o
    ''' Nothing. Devuelve Nothing si se cancela o si no hay combinaciones.
    ''' </summary>
    Public Shared Function Pedir(dueno As Object, combos As IEnumerable(Of String),
                                 actuales As FamiliasCombinaciones,
                                 Optional otra As FamiliasCombinaciones = Nothing,
                                 Optional nombreOtra As String = "") As FamiliasCombinaciones
        If combos Is Nothing OrElse Not combos.Any() Then
            MessageBox.Show("No hay combinaciones cargadas. Importa primero las fuerzas de ETABS.",
                            "Combinaciones", MessageBoxButton.OK, MessageBoxImage.Information)
            Return Nothing
        End If
        ' Desde WinForms puede no haber Application todavía (lo crean las ventanas WPF).
        If Application.Current Is Nothing Then
            Dim app As New Application() With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
        End If
        Dim dlg As New FamiliasCombinacionesDialog(combos, actuales, otra, nombreOtra)
        Dim w = TryCast(dueno, Window)
        Dim f = TryCast(dueno, System.Windows.Forms.Form)
        If w IsNot Nothing Then
            dlg.Owner = w
        ElseIf f IsNot Nothing Then
            Dim ayuda As New Interop.WindowInteropHelper(dlg) With {.Owner = f.Handle}
        Else
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen
        End If
        Return If(dlg.ShowDialog() = True, dlg.Resultado, Nothing)
    End Function

    Private _cargando As Boolean

    Private Sub Cargar(f As FamiliasCombinaciones)
        _cargando = True
        For Each fam In FamiliasCombinaciones.Todas
            Dim nombres As New HashSet(Of String)(f.De(fam), StringComparer.OrdinalIgnoreCase)
            For Each fila In _filas
                fila.Marcar(fam, nombres.Contains(fila.Nombre))
            Next
        Next
        _cargando = False
        Refrescar()
    End Sub

    ''' <summary>Lo marcado en la tabla.</summary>
    Public Function Leer() As FamiliasCombinaciones
        Dim r As New FamiliasCombinaciones()
        For Each fam In FamiliasCombinaciones.Todas
            For Each fila In _filas
                If fila.Tiene(fam) Then r.De(fam).Add(fila.Nombre)
            Next
        Next
        Return r
    End Function

    Private Sub Refrescar()
        If _cargando Then Return
        Dim r = Leer()
        Dim cabeceras = {Cab0, Cab1, Cab2, Cab3, Cab4}
        For Each fam In FamiliasCombinaciones.Todas
            cabeceras(CInt(fam)).Content = New TextBlock With {
                .Text = $"{FamiliasCombinaciones.Titulo(fam)}{Environment.NewLine}({r.De(fam).Count})",
                .TextAlignment = TextAlignment.Center, .TextWrapping = TextWrapping.Wrap, .FontSize = 12}
            cabeceras(CInt(fam)).ToolTip = "Clic: marcar o desmarcar todas las filas visibles"
        Next
        Dim avisos = CombinacionesFamiliasService.Avisos(r)
        Dim sin = _filas.Where(Function(f) f.SinClasificar).Count()
        If sin > 0 Then avisos.Insert(0, $"{sin} de {_filas.Count} combinaciones sin clasificar: no se usan.")
        LblAvisos.Text = String.Join(Environment.NewLine, avisos)
    End Sub

    Private Function Visibles() As List(Of FilaFamilias)
        Dim q = If(TxtBuscar.Text, "").Trim()
        Return _filas.Where(Function(f) (q = "" OrElse f.Nombre.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) AndAlso
                                        (ChkSinClasificar.IsChecked <> True OrElse f.SinClasificar)).ToList()
    End Function

    Private Sub Filtro_Changed(sender As Object, e As RoutedEventArgs)
        If Grilla Is Nothing OrElse ChkSinClasificar Is Nothing Then Return
        Grilla.ItemsSource = Visibles()
    End Sub

    Private Sub Cabecera_Click(sender As Object, e As RoutedEventArgs)
        Dim fam = CType(CInt(DirectCast(sender, Button).Tag), eFamiliaCombo)
        ' Las filas en pantalla: con "solo sin clasificar" el filtro no se
        ' recalcula al marcar, para no esconder lo que se está editando.
        Dim filas = Grilla.Items.OfType(Of FilaFamilias)().ToList()
        Dim marcar = filas.Any(Function(f) Not f.Tiene(fam))
        _cargando = True
        For Each f In filas
            f.Marcar(fam, marcar)
        Next
        _cargando = False
        Refrescar()
    End Sub

    Private Sub BtnProponer_Click(sender As Object, e As RoutedEventArgs)
        Cargar(CombinacionesFamiliasService.ProponerTodas(_filas.Select(Function(f) f.Nombre)))
    End Sub

    Private Sub BtnOtra_Click(sender As Object, e As RoutedEventArgs)
        Cargar(_otra)
    End Sub

    Private Sub BtnLimpiar_Click(sender As Object, e As RoutedEventArgs)
        Cargar(New FamiliasCombinaciones())
    End Sub

    Private Sub BtnAplicar_Click(sender As Object, e As RoutedEventArgs)
        Resultado = Leer()
        DialogResult = True
    End Sub

    Private Sub BtnCancelar_Click(sender As Object, e As RoutedEventArgs)
        DialogResult = False
    End Sub

End Class

''' <summary>Fila de la tabla: una combinación y las familias en que está.</summary>
Public Class FilaFamilias
    Inherits ObservableVM

    Private ReadOnly _en(4) As Boolean

    Public Property Nombre As String = ""

    Public Function Tiene(f As eFamiliaCombo) As Boolean
        Return _en(CInt(f))
    End Function

    Public Sub Marcar(f As eFamiliaCombo, valor As Boolean)
        If _en(CInt(f)) = valor Then Return
        _en(CInt(f)) = valor
        OnPropertyChanged(f.ToString())
        OnPropertyChanged(NameOf(SinClasificar))
    End Sub

    Public ReadOnly Property SinClasificar As Boolean
        Get
            Return Not _en.Any(Function(x) x)
        End Get
    End Property

    Public Property GravServicio As Boolean
        Get
            Return _en(0)
        End Get
        Set(value As Boolean)
            Marcar(eFamiliaCombo.GravServicio, value)
        End Set
    End Property

    Public Property SismoServicio As Boolean
        Get
            Return _en(1)
        End Get
        Set(value As Boolean)
            Marcar(eFamiliaCombo.SismoServicio, value)
        End Set
    End Property

    Public Property GravDiseno As Boolean
        Get
            Return _en(2)
        End Get
        Set(value As Boolean)
            Marcar(eFamiliaCombo.GravDiseno, value)
        End Set
    End Property

    Public Property SismoDiseno As Boolean
        Get
            Return _en(3)
        End Get
        Set(value As Boolean)
            Marcar(eFamiliaCombo.SismoDiseno, value)
        End Set
    End Property

    Public Property Traccion As Boolean
        Get
            Return _en(4)
        End Get
        Set(value As Boolean)
            Marcar(eFamiliaCombo.Traccion, value)
        End Set
    End Property

End Class
