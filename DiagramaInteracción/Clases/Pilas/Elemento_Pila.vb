Imports System.Runtime.Serialization

<Serializable>
Public Class Elemento_Pila

    Public Name_Elemento As String
    Public Name_Label As String
    Public Df As Single
    Public Dc As Single
    Public L_Pila As Single
    Public fc As Integer

    Public Ps_Estatica As Single
    Public Ps_Dinamica As Single
    Public Pu_Estatica As Single
    Public Pu_Dinamica As Single
    Public P_Traccion As Single

    Public Check1_PsE As Single
    Public Check2_PsD As Single
    Public Check3_PuE As Single
    Public Check4_PuD As Single
    Public Check5_PuT As Single

    Public EsfE_Trans As Single
    Public EsfD_Trans As Single
    Public Relacion_EsfE As Double
    Public Relacion_EsfD As Double
    Public Vn As Single
    Public Vu As Single
    Public Check_V2 As String
    Public Check_V3 As String
    Public FactorShear As Single
    Public Cuantia As Single
    Public Factor_Diagonal As Single
    Public Combinacion_Factor_Diagonal As String
    Public Factor_CortesH As Single
    Public combinacion_Factor_CortesH As String

    ''' <summary>Factor manual ingresado por el usuario (0 = usar calculado).</summary>
    <OptionalField> Public Factor_Manual_DI As Single = 0

    ' Coordenadas globales X,Y de la pila en el plano de cimentación. Se resuelven
    ' desde Proyecto.Elementos.Joints cruzando Name_Label contra ObjectLabel (nodo
    ' de menor Z). Legacy sin coords: TieneCoordenadas = False y la planta las
    ' considera "sin ubicar" para mostrar el warning de importación.
    <OptionalField> Public CoordX As Single
    <OptionalField> Public CoordY As Single
    <OptionalField> Public TieneCoordenadas As Boolean = False

    <OnDeserialized>
    Private Sub InicializarDefaults(ctx As StreamingContext)
        ' Factor_Manual_DI = 0 → sin override (proyectos guardados antes de esta versión)
        ' CoordX/Y, TieneCoordenadas → en legacy quedan en 0/False y se resuelven on-demand.
        ' Listas: si el stream las trae a Nothing (proyectos pre-OptionalField o
        ' elementos creados fuera del flujo normal), se re-inicializan vacías.
        If Matriz_PS Is Nothing Then Matriz_PS = New List(Of Single)
        If Matriz_MS Is Nothing Then Matriz_MS = New List(Of Single)
        If Matriz_PU Is Nothing Then Matriz_PU = New List(Of Single)
        If Matriz_MU Is Nothing Then Matriz_MU = New List(Of Single)
        If Matriz_V2 Is Nothing Then Matriz_V2 = New List(Of Single)
        If Matriz_V3 Is Nothing Then Matriz_V3 = New List(Of Single)
        If Matriz_Combinaciones Is Nothing Then Matriz_Combinaciones = New List(Of String)
        If Matriz_DI_Mn Is Nothing Then Matriz_DI_Mn = New List(Of Single)
        If Matriz_DI_Pn Is Nothing Then Matriz_DI_Pn = New List(Of Single)
        If Matriz_DI_PhiMn Is Nothing Then Matriz_DI_PhiMn = New List(Of Single)
        If Matriz_DI_PhiPn Is Nothing Then Matriz_DI_PhiPn = New List(Of Single)
    End Sub

    ' Envolvente C/D con el override manual: el manual solo gana si es mayor que el
    ' calculado (regla: "el manual rescata al elemento, no lo empeora"). Usar estas
    ' propiedades en todo reporte / dashboard para que la regla no se duplique.
    Public ReadOnly Property F_Diagonal_Efectivo As Single
        Get
            Return If(Factor_Manual_DI > Factor_Diagonal, Factor_Manual_DI, Factor_Diagonal)
        End Get
    End Property

    Public ReadOnly Property F_CortesH_Efectivo As Single
        Get
            Return If(Factor_Manual_DI > Factor_CortesH, Factor_Manual_DI, Factor_CortesH)
        End Get
    End Property

    ' Listas de combinaciones: <OptionalField> para proyectos viejos y
    ' además inicializadas en línea para que New() las deje listas.
    ' OnDeserialized las reinicializa si el stream las trae a Nothing.
    <OptionalField> Public Matriz_PS As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_MS As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_PU As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_MU As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_V2 As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_V3 As List(Of Single) = New List(Of Single)

    <OptionalField> Public Matriz_Combinaciones As List(Of String) = New List(Of String)

    Public Ag_C As Single
    Public Ag_F As Single

    Public N_Barra_Long As String
    Public Cant_Barras_Long As Integer
    Public Acero_Long As Single
    Public N_Barra_Trans As String
    Public Separacion_Trans As Single

    Public Opcion_Hueca As String
    Public Esp_Anillo As Single

    <OptionalField> Public Matriz_DI_Mn As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_DI_Pn As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_DI_PhiMn As List(Of Single) = New List(Of Single)
    <OptionalField> Public Matriz_DI_PhiPn As List(Of Single) = New List(Of Single)
End Class
