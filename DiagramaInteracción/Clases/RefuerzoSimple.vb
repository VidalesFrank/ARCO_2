
<Serializable>
Public Class RefuerzoSimple
    Public Id_Patron As Integer
    Public Name_Barra As String
    Public Db As Single
    Public Asb As Single
    Public Coordenada_X As Single
    Public Coordenada_Y As Single

    ' fy propio de la barra [MPa]. 0 = usar el fy que recibe el motor (barras
    ' corrientes, 420). La malla electrosoldada de muros lleva 490
    ' (MuroService.FY_MALLA). Campo opcional: los .esm viejos deserializan 0.
    <System.Runtime.Serialization.OptionalField> Public Fy As Single

    ''' <summary>fy efectivo de la barra: el propio si lo tiene, si no el general.</summary>
    Public Function FyEfectivo(fyGeneral As Single) As Single
        Return If(Fy > 0, Fy, fyGeneral)
    End Function

    Public Sub New(id_patron As Integer, name_Barra As String, db As Single, asb As Single, coord_X As Single, coord_Y As Single)
        Me.Id_Patron = id_patron
        Me.Name_Barra = name_Barra
        Me.Db = db
        Me.Asb = asb
        Me.Coordenada_X = coord_X
        Me.Coordenada_Y = coord_Y
    End Sub

End Class
