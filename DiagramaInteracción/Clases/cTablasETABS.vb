<Serializable>
Public Class cTablasETABS
    Public Property TablaJointCoordinates As DataTable
    Public Property TablaOEJoints As DataTable
    Public Property TablaOEFrames As DataTable
    Public Property TablaOEShells As DataTable
    Public Property TablaStoryDrifts As DataTable
    Public Property TablaColumnConnect As DataTable
    Public Property TablaBeamConnect As DataTable
    Public Property TablaPierSection As DataTable
    Public Property TablaConcrete As DataTable
    Public Property TablaFrameSection As DataTable
    Public Property TablaShellSection As DataTable
    Public Property TablaFrameAssign As DataTable
    Public Property TablaShellAssign As DataTable
    Public Property TablaBaseReactions As DataTable

    ' Desplazamientos de piso de ETABS (Story Max Over Avg Displacements o Diaphragm Center Of Mass
    ' Displacements) para el laboratorio de elementos de borde: las derivas se calculan a partir de ellos.
    ' Campos (no propiedades) para poder marcarlos <OptionalField>: los .esm anteriores no los traen.
    <System.Runtime.Serialization.OptionalField> Public TablaDesplazPiso As DataTable
    <System.Runtime.Serialization.OptionalField> Public HojaDesplazPiso As String

End Class
