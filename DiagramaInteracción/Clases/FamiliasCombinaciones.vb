Imports System.Runtime.Serialization

''' <summary>Familia de una combinación de carga en cimentaciones profundas.</summary>
Public Enum eFamiliaCombo
    GravServicio = 0
    SismoServicio = 1
    GravDiseno = 2
    SismoDiseno = 3
    Traccion = 4
End Enum

''' <summary>
''' Clasificación de las combinaciones en las cinco familias que piden los
''' chequeos de cimentación profunda. La comparten Pilas (01) y Pilotes (14),
''' con el mismo diálogo (FamiliasCombinacionesDialog):
'''
'''   Gravitacional de servicio   Ps estática   → suelo (estático) y 0.25·f'c·Ag
'''   Sísmica de servicio         Ps dinámica   → suelo (dinámico) y 0.33·f'c·Ag
'''   Gravitacional de diseño     Pu estática   → 0.35·f'c·Ag, P-M, cortante
'''   Sísmica de diseño           Pu dinámica   → 0.35·f'c·Ag, P-M, cortante
'''   Tracción                    Pu mínima     → φ·fy·As
'''
''' Una combinación puede estar en varias familias (p. ej. 0.9CM+1.0OrtX es
''' sísmica de diseño y de tracción).
''' </summary>
<Serializable>
Public Class FamiliasCombinaciones

    Public GravServicio As New List(Of String)
    Public SismoServicio As New List(Of String)
    Public GravDiseno As New List(Of String)
    Public SismoDiseno As New List(Of String)
    Public Traccion As New List(Of String)

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If GravServicio Is Nothing Then GravServicio = New List(Of String)
        If SismoServicio Is Nothing Then SismoServicio = New List(Of String)
        If GravDiseno Is Nothing Then GravDiseno = New List(Of String)
        If SismoDiseno Is Nothing Then SismoDiseno = New List(Of String)
        If Traccion Is Nothing Then Traccion = New List(Of String)
    End Sub

    Public Shared ReadOnly Property Todas As eFamiliaCombo()
        Get
            Return {eFamiliaCombo.GravServicio, eFamiliaCombo.SismoServicio,
                    eFamiliaCombo.GravDiseno, eFamiliaCombo.SismoDiseno, eFamiliaCombo.Traccion}
        End Get
    End Property

    Public Function De(f As eFamiliaCombo) As List(Of String)
        Select Case f
            Case eFamiliaCombo.GravServicio : Return GravServicio
            Case eFamiliaCombo.SismoServicio : Return SismoServicio
            Case eFamiliaCombo.GravDiseno : Return GravDiseno
            Case eFamiliaCombo.SismoDiseno : Return SismoDiseno
            Case Else : Return Traccion
        End Select
    End Function

    Public Shared Function Titulo(f As eFamiliaCombo) As String
        Select Case f
            Case eFamiliaCombo.GravServicio : Return "Gravitacional de servicio"
            Case eFamiliaCombo.SismoServicio : Return "Sísmica de servicio"
            Case eFamiliaCombo.GravDiseno : Return "Gravitacional de diseño"
            Case eFamiliaCombo.SismoDiseno : Return "Sísmica de diseño"
            Case Else : Return "Tracción"
        End Select
    End Function

    ''' <summary>Ninguna familia tiene combinaciones: el proyecto no está clasificado.</summary>
    Public Function EstaVacia() As Boolean
        Return Todas.All(Function(f) De(f).Count = 0)
    End Function

    ''' <summary>Servicio = gravitacional ∪ sísmica (capacidad del suelo).</summary>
    Public Function Servicio() As List(Of String)
        Return GravServicio.Union(SismoServicio, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    ''' <summary>Diseño = gravitacional ∪ sísmica (resistencia del concreto).</summary>
    Public Function Diseno() As List(Of String)
        Return GravDiseno.Union(SismoDiseno, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    ''' <summary>Toda combinación clasificada en alguna familia, sin repetir.</summary>
    Public Function Union() As List(Of String)
        Return Todas.SelectMany(Function(f) De(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Public Sub CopiarDe(otra As FamiliasCombinaciones)
        If otra Is Nothing Then Return
        For Each f In Todas
            Dim origen = otra.De(f).ToList()
            De(f).Clear()
            De(f).AddRange(origen)
        Next
    End Sub

    Public Function Clonar() As FamiliasCombinaciones
        Dim n As New FamiliasCombinaciones()
        n.CopiarDe(Me)
        Return n
    End Function

End Class
