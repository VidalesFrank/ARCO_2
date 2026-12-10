Imports ARCO.eNumeradores

' ═══════════════════════════════════════════════════════════════════════════════
'  Selección de muros protagónicos — borrador editable, sin UI.
'
'  Parte de lo guardado en cMuros (criterio + ajustes del ingeniero), deja probar
'  otros umbrales e incluir o sacar muros, y solo toca el proyecto en Guardar.
'  La regla es la de MurosMacroService.NumeroProtagonicos: aquí no se repite.
' ═══════════════════════════════════════════════════════════════════════════════
Public Class SeleccionProtagonicos

    Public Class Fila
        Public Property Muro As Muro
        ''' <summary>Puesto por %Vb dentro de su dirección (0 = el mayor).</summary>
        Public Property Orden As Integer
        Public Property Porc As Double
        ''' <summary>%Vb acumulado hasta este muro, incluido (fracción).</summary>
        Public Property Acumulado As Double
        ''' <summary>Lo que dice la regla, sin ajustes.</summary>
        Public Property Auto As Boolean
        Public Property Protagonico As Boolean

        Public ReadOnly Property Nombre As String
            Get
                Return If(String.IsNullOrWhiteSpace(Muro.Label), Muro.Name, Muro.Label)
            End Get
        End Property
        ''' <summary>+1 incluido a mano, −1 retirado a mano, 0 = lo que dice la regla.</summary>
        Public ReadOnly Property Ajuste As Integer
            Get
                Return If(Protagonico = Auto, 0, If(Protagonico, 1, -1))
            End Get
        End Property
    End Class

    Private ReadOnly _incluidos As New HashSet(Of String)
    Private ReadOnly _excluidos As New HashSet(Of String)
    Private ReadOnly _filas As New Dictionary(Of eDireccion, List(Of Fila))
    Private ReadOnly _corte As New Dictionary(Of eDireccion, MurosMacroService.eCorteProtagonicos)

    Public ReadOnly Property Criterio As MurosMacroService.CriterioProtagonicos

    Public Sub New(cm As cMuros)
        Criterio = MurosMacroService.CriterioProtagonicos.De(cm)
        If cm IsNot Nothing Then
            _incluidos.UnionWith(cm.Prot_Incluidos)
            _excluidos.UnionWith(cm.Prot_Excluidos)
        End If
        For Each dirr In {eDireccion.X, eDireccion.Y}
            Dim l As New List(Of Fila)
            Dim acum As Double = 0
            For Each m In MurosMacroService.OrdenadosPorVb(cm?.Lista_Muros, dirr)
                acum += m.Porc_Vs
                l.Add(New Fila With {.Muro = m, .Orden = l.Count, .Porc = m.Porc_Vs, .Acumulado = acum})
            Next
            _filas(dirr) = l
        Next
        Recalcular()
    End Sub

    Public ReadOnly Property Filas(dirr As eDireccion) As List(Of Fila)
        Get
            Return _filas(dirr)
        End Get
    End Property

    Public ReadOnly Property Corte(dirr As eDireccion) As MurosMacroService.eCorteProtagonicos
        Get
            Return _corte(dirr)
        End Get
    End Property

    Public ReadOnly Property HayCortante As Boolean
        Get
            Return _filas.Values.Any(Function(l) l.Any(Function(f) f.Porc > 0))
        End Get
    End Property

    ''' <summary>Aplica el criterio y, encima, los ajustes a mano.</summary>
    Public Sub Recalcular()
        For Each par In _filas
            Dim motivo As MurosMacroService.eCorteProtagonicos
            Dim nAuto = MurosMacroService.NumeroProtagonicos(par.Value.Select(Function(f) f.Porc).ToList(), Criterio, motivo)
            _corte(par.Key) = motivo
            For Each f In par.Value
                f.Auto = f.Orden < nAuto
                f.Protagonico = (f.Auto OrElse _incluidos.Contains(f.Muro.Name)) AndAlso Not _excluidos.Contains(f.Muro.Name)
            Next
        Next
    End Sub

    ''' <summary>Mete o saca un muro del grupo. Si vuelve a coincidir con la regla, deja de ser un ajuste.</summary>
    Public Sub Alternar(f As Fila)
        Dim nuevo = Not f.Protagonico
        _incluidos.Remove(f.Muro.Name)
        _excluidos.Remove(f.Muro.Name)
        If nuevo <> f.Auto Then
            If nuevo Then _incluidos.Add(f.Muro.Name) Else _excluidos.Add(f.Muro.Name)
        End If
        Recalcular()
    End Sub

    Public Sub QuitarAjustes()
        _incluidos.Clear()
        _excluidos.Clear()
        Recalcular()
    End Sub

    ''' <summary>Cuántos muros difieren hoy de lo que dice la regla.</summary>
    Public ReadOnly Property NumeroAjustes As Integer
        Get
            Return _filas.Values.Sum(Function(l) l.Where(Function(f) f.Ajuste <> 0).Count())
        End Get
    End Property

    ''' <summary>(nº de protagónicos, fracción del cortante) de la dirección.</summary>
    Public Function Resumen(dirr As eDireccion) As Tuple(Of Integer, Double)
        Dim l = _filas(dirr).Where(Function(f) f.Protagonico).ToList()
        Return Tuple.Create(l.Count, l.Sum(Function(f) f.Porc))
    End Function

    ''' <summary>Lo mismo con los valores de la empresa y sin ajustes, para comparar.</summary>
    Public Function ResumenEmpresa(dirr As eDireccion) As Tuple(Of Integer, Double)
        Dim porc = _filas(dirr).Select(Function(f) f.Porc).ToList()
        Dim k = MurosMacroService.NumeroProtagonicos(porc, New MurosMacroService.CriterioProtagonicos())
        Return Tuple.Create(k, porc.Take(k).Sum())
    End Function

    ''' <summary>Escribe criterio y ajustes en el proyecto y reclasifica los muros.</summary>
    Public Sub Guardar(cm As cMuros)
        cm.Opt_Prot_Minimo = CSng(Criterio.Minimo)
        cm.Opt_Prot_Maximo = CSng(Criterio.Maximo)
        cm.Opt_Prot_Salto = CSng(Criterio.Salto)
        cm.Prot_Incluidos = _incluidos.ToList()
        cm.Prot_Excluidos = _excluidos.ToList()
        MurosMacroService.ActualizarProtagonicos(cm)
    End Sub

End Class
