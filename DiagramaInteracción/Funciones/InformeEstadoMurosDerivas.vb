Imports System.Runtime.Serialization

''' <summary>Un piso del perfil de derivas del informe. Derivas en fracción (0.008 = 0.8 %); NaN = sin dato.</summary>
<Serializable>
Public Class FilaDerivaInforme
    Public Piso As String = ""
    Public Z As Double
    Public X As Double = Double.NaN
    Public Y As Double = Double.NaN
    ''' <summary>Modelo fisurado (E·Icr), SIN el factor 0.7.</summary>
    Public CrX As Double = Double.NaN
    Public CrY As Double = Double.NaN
End Class

''' <summary>
''' Perfil de derivas que usa el Informe de Estado: el que ARCO lee de ETABS (tabla de
''' desplazamientos guardada o Story Drifts, y el modelo fisurado del menú Derivas), que el
''' ingeniero puede revisar y corregir en el diálogo del informe. Se guarda en el proyecto
''' (cMuros.PerfilDerivasInforme) solo si se editó; Nothing = leer siempre de ETABS.
''' </summary>
<Serializable>
Public Class PerfilDerivasInforme
    ''' <summary>De dónde salió el perfil original ("desplazamientos de piso", "Story Drifts"…).</summary>
    Public Fuente As String = ""
    ''' <summary>True si el ingeniero cambió algún valor respecto a lo leído de ETABS.</summary>
    Public Editado As Boolean
    Public Filas As New List(Of FilaDerivaInforme)

    <OnDeserialized>
    Private Sub AlDeserializar(ctx As StreamingContext)
        If Filas Is Nothing Then Filas = New List(Of FilaDerivaInforme)
        If Fuente Is Nothing Then Fuente = ""
    End Sub

    Public ReadOnly Property TieneDatos As Boolean
        Get
            Return Filas.Any(Function(f) Not Double.IsNaN(f.X) OrElse Not Double.IsNaN(f.Y))
        End Get
    End Property

    ''' <summary>Arma el perfil (un renglón por piso, de abajo hacia arriba) con lo que ARCO leyó del proyecto.</summary>
    Public Shared Function DesdeDatos(d As DatosInformeEstado) As PerfilDerivasInforme
        Dim p As New PerfilDerivasInforme With {.Fuente = If(d.FuenteDerivas, "")}
        Dim porPiso As New Dictionary(Of String, FilaDerivaInforme)(StringComparer.OrdinalIgnoreCase)
        Dim fila = Function(x As DerivaInforme) As FilaDerivaInforme
                       Dim clave = If(x.Piso, "")
                       Dim f As FilaDerivaInforme = Nothing
                       If Not porPiso.TryGetValue(clave, f) Then
                           f = New FilaDerivaInforme With {.Piso = clave, .Z = x.Z}
                           porPiso(clave) = f
                       End If
                       Return f
                   End Function
        For Each x In d.DerivasX : fila(x).X = x.Deriva : Next
        For Each x In d.DerivasY : fila(x).Y = x.Deriva : Next
        For Each x In d.DerivasCrX : fila(x).CrX = x.Deriva : Next
        For Each x In d.DerivasCrY : fila(x).CrY = x.Deriva : Next
        p.Filas = porPiso.Values.OrderBy(Function(f) f.Z).ToList()
        Return p
    End Function

    ''' <summary>Reemplaza las derivas de los datos del informe por las de este perfil.</summary>
    Public Sub AplicarA(d As DatosInformeEstado)
        Dim orden = Filas.Where(Function(f) f IsNot Nothing).OrderBy(Function(f) f.Z).ToList()
        Dim lista = Function(sel As Func(Of FilaDerivaInforme, Double)) As List(Of DerivaInforme)
                        Return orden.Where(Function(f) Not Double.IsNaN(sel(f))).
                                     Select(Function(f) New DerivaInforme With {.Piso = f.Piso, .Z = f.Z, .Deriva = sel(f)}).ToList()
                    End Function
        d.DerivasX = lista(Function(f) f.X)
        d.DerivasY = lista(Function(f) f.Y)
        d.DerivasCrX = lista(Function(f) f.CrX)
        d.DerivasCrY = lista(Function(f) f.CrY)
        If Not TieneDatos Then
            d.FuenteDerivas = ""
        ElseIf Editado Then
            d.FuenteDerivas = If(String.IsNullOrEmpty(Fuente), "perfil ingresado por el ingeniero",
                                 Fuente & ", revisado por el ingeniero")
        Else
            d.FuenteDerivas = Fuente
        End If
    End Sub

    Public Function Clonar() As PerfilDerivasInforme
        Return New PerfilDerivasInforme With {
            .Fuente = Fuente, .Editado = Editado,
            .Filas = Filas.Select(Function(f) New FilaDerivaInforme With {
                .Piso = f.Piso, .Z = f.Z, .X = f.X, .Y = f.Y, .CrX = f.CrX, .CrY = f.CrY}).ToList()}
    End Function
End Class
