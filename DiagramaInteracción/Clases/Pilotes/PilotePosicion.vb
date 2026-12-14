Imports System.Runtime.Serialization

''' <summary>
''' Posición de un pilote dentro de un TipoDado, en coordenadas locales del
''' dado (origen en el centroide del polígono de planta del dado, en metros).
''' Referencia al TipoPilote por nombre — sobrevive a BinaryFormatter mejor que
''' un puntero, y es el mismo patrón que usan SeccionMuro y cZapata.
''' </summary>
<Serializable>
Public Class PilotePosicion

    Public Property X_Local As Double
    Public Property Y_Local As Double

    ''' <summary>Nombre del TipoPilote en el catálogo del proyecto.</summary>
    Public Property NombreTipoPilote As String = ""

    ' ── Momento residual por pilote (Pieza 3, dado flexible) ─────
    ' OBSOLETOS desde 2026-12-14: el cálculo ya no los escribe (el tipo de dado
    ' lo comparten varios dados y se pisaban). Se conservan para abrir .esm
    ' viejos. Usar Dado.M_Residual_X/Y_Pilote y DadoChequeosService.EvaluarFlexoPilotes.
    ''' <summary>Momento residual por flexión del dado, alrededor del eje X local [kN·m].</summary>
    <OptionalField> Public M_Residual_X As Double

    ''' <summary>Momento residual por flexión del dado, alrededor del eje Y local [kN·m].</summary>
    <OptionalField> Public M_Residual_Y As Double

    ''' <summary>C/D de flexo-compresión biaxial (Bresler). 0 = no aplica.</summary>
    <OptionalField> Public CD_FlexoCompresion As Double

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If NombreTipoPilote Is Nothing Then NombreTipoPilote = ""
    End Sub

    Public Sub New()
    End Sub

    Public Sub New(x As Double, y As Double, nombreTipo As String)
        Me.X_Local = x
        Me.Y_Local = y
        Me.NombreTipoPilote = nombreTipo
    End Sub

End Class
