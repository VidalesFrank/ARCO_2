Imports System.Collections.ObjectModel

''' <summary>
''' Wrapper observable sobre TipoDado. Mantiene colecciones observables de
''' vértices y pilotes para que el editor WPF se refresque automáticamente.
''' </summary>
Public Class TipoDadoVM
    Inherits ObservableVM

    Public ReadOnly Modelo As TipoDado

    ''' <summary>
    ''' IMPORTANTE: son Property (no Field). El Binding WPF reflexiona sobre
    ''' properties; si fueran `Public ReadOnly ... As ObservableCollection`
    ''' el DataGrid quedaría silenciosamente vacío sin error en Debug Output.
    ''' </summary>
    Public ReadOnly Property Vertices As New ObservableCollection(Of VerticeVM)
    Public ReadOnly Property Pilotes As New ObservableCollection(Of PilotePosicionVM)

    ''' <summary>
    ''' Se dispara cada vez que la geometría del dado cambia por cualquier
    ''' vía: edición numérica en tablas, drag en canvas, generador, agregar
    ''' o borrar un vértice o un pilote. El code-behind del Window se
    ''' suscribe para redibujar el canvas sin tener que hookear cada VerticeVM.
    ''' </summary>
    Public Event GeometriaCambiada As EventHandler

    Public Sub New(modelo As TipoDado)
        Me.Modelo = modelo
        For Each v In modelo.Poligono
            EnlazarVertice(New VerticeVM(v))
        Next
        For Each p In modelo.Pilotes
            EnlazarPilote(New PilotePosicionVM(p))
        Next
    End Sub

    Private Sub EnlazarVertice(vm As VerticeVM)
        AddHandler vm.PropertyChanged, AddressOf OnHijoCambiado
        Vertices.Add(vm)
    End Sub

    Private Sub EnlazarPilote(vm As PilotePosicionVM)
        AddHandler vm.PropertyChanged, AddressOf OnHijoCambiado
        Pilotes.Add(vm)
    End Sub

    Private Sub OnHijoCambiado(sender As Object, e As ComponentModel.PropertyChangedEventArgs)
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
    End Sub

    Public Property Nombre As String
        Get
            Return Modelo.Nombre
        End Get
        Set(value As String)
            If Modelo.Nombre <> value Then
                Modelo.Nombre = If(value, "")
                OnPropertyChanged()
                OnPropertyChanged(NameOf(Resumen))
            End If
        End Set
    End Property

    Public Property Descripcion As String
        Get
            Return Modelo.Descripcion
        End Get
        Set(value As String)
            If Modelo.Descripcion <> value Then
                Modelo.Descripcion = If(value, "")
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property Espesor As Double
        Get
            Return Modelo.Espesor
        End Get
        Set(value As Double)
            If Modelo.Espesor <> value Then
                Modelo.Espesor = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    ''' <summary>
    ''' Recubrimiento inferior [m]. Posición del centroide del acero de los tensores.
    ''' Reemplazó al viejo Recubrimiento único en el modelo de datos.
    ''' </summary>
    Public Property Recub_Inf As Double
        Get
            Return Modelo.Recub_Inf
        End Get
        Set(value As Double)
            If Modelo.Recub_Inf <> value Then
                Modelo.Recub_Inf = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    ''' <summary>Recubrimiento superior [m]. Para la cara expuesta del dado.</summary>
    Public Property Recub_Sup As Double
        Get
            Return Modelo.Recub_Sup
        End Get
        Set(value As Double)
            If Modelo.Recub_Sup <> value Then
                Modelo.Recub_Sup = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    ''' <summary>Recubrimiento lateral [m]. Holgura entre el borde del polígono y los pilotes.</summary>
    Public Property Recub_Lat As Double
        Get
            Return Modelo.Recub_Lat
        End Get
        Set(value As Double)
            If Modelo.Recub_Lat <> value Then
                Modelo.Recub_Lat = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property Fc As Double
        Get
            Return Modelo.Fc
        End Get
        Set(value As Double)
            If Modelo.Fc <> value Then
                Modelo.Fc = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property Fy As Double
        Get
            Return Modelo.Fy
        End Get
        Set(value As Double)
            If Modelo.Fy <> value Then
                Modelo.Fy = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property LadoColumna_X As Double
        Get
            Return Modelo.LadoColumna_X
        End Get
        Set(value As Double)
            If Modelo.LadoColumna_X <> value Then
                Modelo.LadoColumna_X = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property LadoColumna_Y As Double
        Get
            Return Modelo.LadoColumna_Y
        End Get
        Set(value As Double)
            If Modelo.LadoColumna_Y <> value Then
                Modelo.LadoColumna_Y = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    ''' <summary>Centro de la columna en ejes locales del dado [m] (punto de inserción).</summary>
    Public Property ColumnaX As Double
        Get
            Return Modelo.ColumnaX
        End Get
        Set(value As Double)
            If Modelo.ColumnaX <> value Then
                Modelo.ColumnaX = value
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property ColumnaY As Double
        Get
            Return Modelo.ColumnaY
        End Get
        Set(value As Double)
            If Modelo.ColumnaY <> value Then
                Modelo.ColumnaY = value
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property Beta_Puntal As Double
        Get
            Return Modelo.Beta_Puntal
        End Get
        Set(value As Double)
            If Modelo.Beta_Puntal <> value Then
                Modelo.Beta_Puntal = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    ' ── Refuerzo inferior del dado (tensores del STM) ─────────────
    Public Property NumBarras_Inf_X As Integer
        Get
            Return Modelo.NumBarras_Inf_X
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Inf_X <> value Then
                Modelo.NumBarras_Inf_X = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_Barras_Inf_X As String
        Get
            Return Modelo.Diametro_Barras_Inf_X
        End Get
        Set(value As String)
            If Modelo.Diametro_Barras_Inf_X <> value Then
                Modelo.Diametro_Barras_Inf_X = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property NumBarras_Inf_Y As Integer
        Get
            Return Modelo.NumBarras_Inf_Y
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Inf_Y <> value Then
                Modelo.NumBarras_Inf_Y = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_Barras_Inf_Y As String
        Get
            Return Modelo.Diametro_Barras_Inf_Y
        End Get
        Set(value As String)
            If Modelo.Diametro_Barras_Inf_Y <> value Then
                Modelo.Diametro_Barras_Inf_Y = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    ' ── Refuerzo superior ────────────────────────────────────────
    Public Property NumBarras_Sup_X As Integer
        Get
            Return Modelo.NumBarras_Sup_X
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Sup_X <> value Then
                Modelo.NumBarras_Sup_X = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_Barras_Sup_X As String
        Get
            Return Modelo.Diametro_Barras_Sup_X
        End Get
        Set(value As String)
            If Modelo.Diametro_Barras_Sup_X <> value Then
                Modelo.Diametro_Barras_Sup_X = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property NumBarras_Sup_Y As Integer
        Get
            Return Modelo.NumBarras_Sup_Y
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Sup_Y <> value Then
                Modelo.NumBarras_Sup_Y = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_Barras_Sup_Y As String
        Get
            Return Modelo.Diametro_Barras_Sup_Y
        End Get
        Set(value As String)
            If Modelo.Diametro_Barras_Sup_Y <> value Then
                Modelo.Diametro_Barras_Sup_Y = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    ' ── Acero adicional ──────────────────────────────────────────
    Public Property NumBarrasAd_Inf_X As Integer
        Get
            Return Modelo.NumBarrasAd_Inf_X
        End Get
        Set(value As Integer)
            If Modelo.NumBarrasAd_Inf_X <> value Then
                Modelo.NumBarrasAd_Inf_X = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_BarrasAd_Inf_X As String
        Get
            Return Modelo.Diametro_BarrasAd_Inf_X
        End Get
        Set(value As String)
            If Modelo.Diametro_BarrasAd_Inf_X <> value Then
                Modelo.Diametro_BarrasAd_Inf_X = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property NumBarrasAd_Inf_Y As Integer
        Get
            Return Modelo.NumBarrasAd_Inf_Y
        End Get
        Set(value As Integer)
            If Modelo.NumBarrasAd_Inf_Y <> value Then
                Modelo.NumBarrasAd_Inf_Y = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_BarrasAd_Inf_Y As String
        Get
            Return Modelo.Diametro_BarrasAd_Inf_Y
        End Get
        Set(value As String)
            If Modelo.Diametro_BarrasAd_Inf_Y <> value Then
                Modelo.Diametro_BarrasAd_Inf_Y = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property NumBarrasAd_Sup_X As Integer
        Get
            Return Modelo.NumBarrasAd_Sup_X
        End Get
        Set(value As Integer)
            If Modelo.NumBarrasAd_Sup_X <> value Then
                Modelo.NumBarrasAd_Sup_X = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_BarrasAd_Sup_X As String
        Get
            Return Modelo.Diametro_BarrasAd_Sup_X
        End Get
        Set(value As String)
            If Modelo.Diametro_BarrasAd_Sup_X <> value Then
                Modelo.Diametro_BarrasAd_Sup_X = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property NumBarrasAd_Sup_Y As Integer
        Get
            Return Modelo.NumBarrasAd_Sup_Y
        End Get
        Set(value As Integer)
            If Modelo.NumBarrasAd_Sup_Y <> value Then
                Modelo.NumBarrasAd_Sup_Y = Math.Max(0, value)
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    Public Property Diametro_BarrasAd_Sup_Y As String
        Get
            Return Modelo.Diametro_BarrasAd_Sup_Y
        End Get
        Set(value As String)
            If Modelo.Diametro_BarrasAd_Sup_Y <> value Then
                Modelo.Diametro_BarrasAd_Sup_Y = If(value, "")
                OnPropertyChanged()
                NotificarRefuerzo()
            End If
        End Set
    End Property

    ' ── Total (base + adicional), el que usa el diseño ───────────
    Public ReadOnly Property Total_Inf_X As String
        Get
            Return TextoTotal(False, "X")
        End Get
    End Property

    Public ReadOnly Property Total_Inf_Y As String
        Get
            Return TextoTotal(False, "Y")
        End Get
    End Property

    Public ReadOnly Property Total_Sup_X As String
        Get
            Return TextoTotal(True, "X")
        End Get
    End Property

    Public ReadOnly Property Total_Sup_Y As String
        Get
            Return TextoTotal(True, "Y")
        End Get
    End Property

    Private Function TextoTotal(superior As Boolean, lado As String) As String
        Dim a = Modelo.AsTotal(superior, lado)
        Return If(a > 0, $"{a:0.0} cm²", "—")
    End Function

    Private Sub NotificarRefuerzo()
        OnPropertyChanged(NameOf(Total_Inf_X))
        OnPropertyChanged(NameOf(Total_Inf_Y))
        OnPropertyChanged(NameOf(Total_Sup_X))
        OnPropertyChanged(NameOf(Total_Sup_Y))
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
    End Sub

    ' ── Estribos / confinamiento ─────────────────────────────────
    Public Property Diametro_Estribos As String
        Get
            Return Modelo.Diametro_Estribos
        End Get
        Set(value As String)
            If Modelo.Diametro_Estribos <> value Then
                Modelo.Diametro_Estribos = If(value, "")
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property Separacion_Estribos As Double
        Get
            Return Modelo.Separacion_Estribos
        End Get
        Set(value As Double)
            If Modelo.Separacion_Estribos <> value Then
                Modelo.Separacion_Estribos = Math.Max(0.001, value)
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property Ramas_Estribos_V As Integer
        Get
            Return Modelo.Ramas_Estribos_V
        End Get
        Set(value As Integer)
            If Modelo.Ramas_Estribos_V <> value Then
                Modelo.Ramas_Estribos_V = Math.Max(2, value)
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property Ramas_Estribos_H As Integer
        Get
            Return Modelo.Ramas_Estribos_H
        End Get
        Set(value As Integer)
            If Modelo.Ramas_Estribos_H <> value Then
                Modelo.Ramas_Estribos_H = Math.Max(2, value)
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    ' ── Refuerzo lateral (dados profundos NSR-10 C.14.3) ────────
    Public Property NumBarras_Lat_X As Integer
        Get
            Return Modelo.NumBarras_Lat_X
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Lat_X <> value Then
                Modelo.NumBarras_Lat_X = Math.Max(0, value)
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property NumBarras_Lat_Y As Integer
        Get
            Return Modelo.NumBarras_Lat_Y
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Lat_Y <> value Then
                Modelo.NumBarras_Lat_Y = Math.Max(0, value)
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public Property Diametro_Barras_Lat As String
        Get
            Return Modelo.Diametro_Barras_Lat
        End Get
        Set(value As String)
            If Modelo.Diametro_Barras_Lat <> value Then
                Modelo.Diametro_Barras_Lat = If(value, "")
                OnPropertyChanged()
                RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
            End If
        End Set
    End Property

    Public ReadOnly Property NumPilotes As Integer
        Get
            Return Pilotes.Count
        End Get
    End Property

    Public ReadOnly Property Resumen As String
        Get
            Return $"{Nombre} — {Pilotes.Count} pilotes"
        End Get
    End Property

    ''' <summary>Fuerza refresh del resumen cuando se agrega/quita un pilote.</summary>
    Public Sub NotificarCambioPilotes()
        OnPropertyChanged(NameOf(NumPilotes))
        OnPropertyChanged(NameOf(Resumen))
    End Sub

    ''' <summary>
    ''' Agrega un pilote y lo refleja en el modelo subyacente.
    ''' </summary>
    Public Sub AgregarPilote(x As Double, y As Double, nombreTipo As String)
        Dim p As New PilotePosicion(x, y, nombreTipo)
        Modelo.Pilotes.Add(p)
        EnlazarPilote(New PilotePosicionVM(p))
        NotificarCambioPilotes()
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
    End Sub

    Public Sub BorrarPilote(vm As PilotePosicionVM)
        If vm Is Nothing Then Return
        RemoveHandler vm.PropertyChanged, AddressOf OnHijoCambiado
        Modelo.Pilotes.Remove(vm.Modelo)
        Pilotes.Remove(vm)
        NotificarCambioPilotes()
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
    End Sub

    ''' <summary>
    ''' Inserta un nuevo vértice en el polígono después del índice dado y lo
    ''' refleja en el modelo subyacente. Usado para insertar vértice al hacer
    ''' doble clic sobre una arista del polígono en el editor.
    ''' </summary>
    Public Sub InsertarVertice(indiceDespues As Integer, x As Double, y As Double)
        If indiceDespues < -1 Then indiceDespues = -1
        If indiceDespues > Modelo.Poligono.Count - 1 Then indiceDespues = Modelo.Poligono.Count - 1
        Dim p As New Punto2D(x, y)
        Modelo.Poligono.Insert(indiceDespues + 1, p)
        Dim vm As New VerticeVM(p)
        AddHandler vm.PropertyChanged, AddressOf OnHijoCambiado
        Vertices.Insert(indiceDespues + 1, vm)
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
    End Sub

    ''' <summary>
    ''' Agrega un vértice al final del polígono en una posición razonable
    ''' (duplica el último vértice desplazado 0.5 m en X). El usuario luego
    ''' edita X/Y a su gusto en la tabla.
    ''' </summary>
    Public Sub AgregarVerticeAlFinal()
        Dim xNew As Double = 0, yNew As Double = 0
        If Modelo.Poligono.Count > 0 Then
            Dim ult = Modelo.Poligono(Modelo.Poligono.Count - 1)
            xNew = ult.X + 0.5
            yNew = ult.Y
        End If
        InsertarVertice(Modelo.Poligono.Count - 1, xNew, yNew)
    End Sub

    ''' <summary>
    ''' Borra un vértice del polígono. Protege el mínimo geométrico (3 vértices)
    ''' para que el dado no deje de ser un polígono.
    ''' </summary>
    Public Function BorrarVertice(vm As VerticeVM) As Boolean
        If vm Is Nothing Then Return False
        If Modelo.Poligono.Count <= 3 Then Return False
        RemoveHandler vm.PropertyChanged, AddressOf OnHijoCambiado
        Modelo.Poligono.Remove(vm.Modelo)
        Vertices.Remove(vm)
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
        Return True
    End Function

    ''' <summary>Reemplaza polígono + pilotes (p.ej. al aplicar un generador).</summary>
    Public Sub ReemplazarGeometria(nuevoPoligono As List(Of Punto2D),
                                   nuevosPilotes As List(Of PilotePosicion))
        For Each v In Vertices : RemoveHandler v.PropertyChanged, AddressOf OnHijoCambiado : Next
        For Each p In Pilotes : RemoveHandler p.PropertyChanged, AddressOf OnHijoCambiado : Next
        Modelo.Poligono = nuevoPoligono
        Modelo.Pilotes = nuevosPilotes
        Vertices.Clear()
        For Each v In Modelo.Poligono
            EnlazarVertice(New VerticeVM(v))
        Next
        Pilotes.Clear()
        For Each p In Modelo.Pilotes
            EnlazarPilote(New PilotePosicionVM(p))
        Next
        NotificarCambioPilotes()
        RaiseEvent GeometriaCambiada(Me, EventArgs.Empty)
    End Sub

End Class

''' <summary>
''' VM de un vértice del polígono. Permite edición vía binding al Canvas.
''' </summary>
Public Class VerticeVM
    Inherits ObservableVM

    Public ReadOnly Modelo As Punto2D

    Public Sub New(modelo As Punto2D)
        Me.Modelo = modelo
    End Sub

    Public Property X As Double
        Get
            Return Modelo.X
        End Get
        Set(value As Double)
            If Modelo.X <> value Then
                Modelo.X = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property Y As Double
        Get
            Return Modelo.Y
        End Get
        Set(value As Double)
            If Modelo.Y <> value Then
                Modelo.Y = value
                OnPropertyChanged()
            End If
        End Set
    End Property

End Class

''' <summary>
''' VM de una posición de pilote dentro de un TipoDado.
''' </summary>
Public Class PilotePosicionVM
    Inherits ObservableVM

    Public ReadOnly Modelo As PilotePosicion

    Public Sub New(modelo As PilotePosicion)
        Me.Modelo = modelo
    End Sub

    Public Property X As Double
        Get
            Return Modelo.X_Local
        End Get
        Set(value As Double)
            If Modelo.X_Local <> value Then
                Modelo.X_Local = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property Y As Double
        Get
            Return Modelo.Y_Local
        End Get
        Set(value As Double)
            If Modelo.Y_Local <> value Then
                Modelo.Y_Local = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    Public Property NombreTipoPilote As String
        Get
            Return Modelo.NombreTipoPilote
        End Get
        Set(value As String)
            If Modelo.NombreTipoPilote <> value Then
                Modelo.NombreTipoPilote = If(value, "")
                OnPropertyChanged()
            End If
        End Set
    End Property

End Class
