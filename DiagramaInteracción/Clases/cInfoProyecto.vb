Imports System.Runtime.Serialization

<Serializable>
Public Class cInfoProyecto
    Public Property Nombre As String
    Public Property Direccion As String
    Public Property Ciudad As String
    Public Property Departamento As String
    Public Property Propietario As String
    Public Property Designer As String
    Public Property Year As Integer
    Public Property NPisos As Integer
    Public Property Area As Single
    Public Property SistemaEstructural As eNumeradores.eSistemaEstructural
    Public Property GrupoUso As eNumeradores.eGrupoUso
    Public Property TipoSuelo As eNumeradores.eGrupoSuelo
    Public Property Persona_Responsable As eNumeradores.eResponsables
    Public Property Imagen As Bitmap
    Public Property Ruta_Imagen As String
    ''' <summary>Código interno del proyecto (p. ej. "P-2026-038"). Se usa como prefijo del nombre
    ''' por defecto al exportar reportes. Se escribe desde cada reporte que lo capture.</summary>
    <OptionalField> Public Codigo As String

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If Nombre Is Nothing Then Nombre = ""
        If Direccion Is Nothing Then Direccion = ""
        If Ciudad Is Nothing Then Ciudad = ""
        If Departamento Is Nothing Then Departamento = ""
        If Propietario Is Nothing Then Propietario = ""
        If Designer Is Nothing Then Designer = ""
        If Ruta_Imagen Is Nothing Then Ruta_Imagen = ""
        If Codigo Is Nothing Then Codigo = ""
    End Sub

End Class
