Imports System.Linq

''' <summary>
''' Deshacer (Ctrl+Z) de los cambios de disposición en la planta de pilotes:
''' giros, posición del dado y agrupar / desagrupar apoyos (2026-12-14).
'''
''' Cada foto guarda el ORDEN de cDados con las MISMAS instancias de Dado y,
''' por dado, solo lo que esas acciones tocan. Agrupar saca los Dado de la
''' lista sin modificarlos, así que deshacerlo devuelve los originales con
''' todo lo suyo (tipo, combinaciones, blindaje manual); no es lo mismo que
''' Desagrupar, que crea dados nuevos desde los ApoyoAgrupado.
'''
''' No guarda resultados: después de deshacer se recalcula.
''' Solo vive en memoria (no va al .esm). Importar apoyos lo vacía.
''' </summary>
Public Class PilotesHistorial

    Public Const LIMITE As Integer = 30

    Private Class EstadoDado
        Public Dado As Dado
        Public AnguloPlanta As Double
        Public NombreTipoDado As String
        Public NombreTipoPila As String
        Public AnguloColumna As Double
        Public ModoInsercion As eInsercionDado
        Public CentroManual_X As Double
        Public CentroManual_Y As Double
        Public Agrupados As List(Of ApoyoAgrupado)
    End Class

    Private Class Foto
        Public Descripcion As String
        Public Orden As List(Of Dado)
        Public Estados As List(Of EstadoDado)
    End Class

    Private ReadOnly _pila As New LinkedList(Of Foto)

    Public ReadOnly Property PuedeDeshacer As Boolean
        Get
            Return _pila.Count > 0
        End Get
    End Property

    Public ReadOnly Property Cantidad As Integer
        Get
            Return _pila.Count
        End Get
    End Property

    ''' <summary>Qué deshace el próximo Ctrl+Z ("" si nada).</summary>
    Public ReadOnly Property ProximaDescripcion As String
        Get
            Return If(_pila.Count = 0, "", _pila.First.Value.Descripcion)
        End Get
    End Property

    ''' <summary>Toma la foto ANTES de cambiar.</summary>
    Public Sub Registrar(c As cPilotes, descripcion As String)
        If c Is Nothing Then Return
        Dim f As New Foto With {
            .Descripcion = If(descripcion, ""),
            .Orden = c.Dados.ToList(),
            .Estados = c.Dados.Select(Function(d) New EstadoDado With {
                .Dado = d,
                .AnguloPlanta = d.AnguloPlanta,
                .NombreTipoDado = d.NombreTipoDado, .NombreTipoPila = d.NombreTipoPila,
                .AnguloColumna = d.AnguloColumna,
                .ModoInsercion = d.ModoInsercion,
                .CentroManual_X = d.CentroManual_X,
                .CentroManual_Y = d.CentroManual_Y,
                .Agrupados = If(d.ApoyosAgrupados Is Nothing, New List(Of ApoyoAgrupado), d.ApoyosAgrupados.ToList())
            }).ToList()}
        _pila.AddFirst(f)
        While _pila.Count > LIMITE
            _pila.RemoveLast()
        End While
    End Sub

    ''' <summary>
    ''' Vuelve a la última foto. Devuelve su descripción, o Nothing si no
    ''' había nada que deshacer. No recalcula: eso lo hace quien llama.
    ''' </summary>
    Public Function Deshacer(c As cPilotes) As String
        If c Is Nothing OrElse _pila.Count = 0 Then Return Nothing
        Dim f = _pila.First.Value
        _pila.RemoveFirst()
        c.Dados.Clear()
        c.Dados.AddRange(f.Orden)
        For Each e In f.Estados
            Dim d = e.Dado
            d.AnguloPlanta = e.AnguloPlanta
            d.NombreTipoDado = e.NombreTipoDado
            d.NombreTipoPila = e.NombreTipoPila
            d.AnguloColumna = e.AnguloColumna
            d.ModoInsercion = e.ModoInsercion
            d.CentroManual_X = e.CentroManual_X
            d.CentroManual_Y = e.CentroManual_Y
            If d.ApoyosAgrupados Is Nothing Then d.ApoyosAgrupados = New List(Of ApoyoAgrupado)
            d.ApoyosAgrupados.Clear()
            d.ApoyosAgrupados.AddRange(e.Agrupados)
            If Not d.EsCombinado() Then
                d.CD_Flexion_Combinado = 0
                d.CD_Cortante_Combinado = 0
            End If
        Next
        Return f.Descripcion
    End Function

    ''' <summary>Quita la última foto (la acción terminó sin cambiar nada).</summary>
    Public Sub DescartarUltima()
        If _pila.Count > 0 Then _pila.RemoveFirst()
    End Sub

    Public Sub Limpiar()
        _pila.Clear()
    End Sub

End Class
