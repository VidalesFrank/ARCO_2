Imports System.Windows.Input

''' <summary>
''' Implementación compacta de ICommand para bindear comandos desde XAML a
''' métodos de un ViewModel. Soporta parámetros opcionales via lambda.
''' </summary>
Public Class RelayCommand
    Implements ICommand

    Private ReadOnly _execute As Action(Of Object)
    Private ReadOnly _canExecute As Func(Of Object, Boolean)

    Private _handlers As EventHandler

    ''' <summary>
    ''' Enganchado también a CommandManager.RequerySuggested: WPF vuelve a
    ''' preguntar CanExecute tras cada interacción. Sin esto, un comando que
    ''' arrancaba deshabilitado (p. ej. "Seleccionar combinaciones" antes de
    ''' importar) se quedaba deshabilitado para siempre.
    ''' </summary>
    Public Custom Event CanExecuteChanged As EventHandler Implements ICommand.CanExecuteChanged
        AddHandler(value As EventHandler)
            AddHandler CommandManager.RequerySuggested, value
            _handlers = CType([Delegate].Combine(_handlers, value), EventHandler)
        End AddHandler
        RemoveHandler(value As EventHandler)
            RemoveHandler CommandManager.RequerySuggested, value
            _handlers = CType([Delegate].Remove(_handlers, value), EventHandler)
        End RemoveHandler
        RaiseEvent(sender As Object, e As EventArgs)
            If _handlers IsNot Nothing Then _handlers.Invoke(sender, e)
        End RaiseEvent
    End Event

    Public Sub New(execute As Action)
        Me.New(Sub(x) execute())
    End Sub

    Public Sub New(execute As Action, canExecute As Func(Of Boolean))
        Me.New(Sub(x) execute(), Function(x) canExecute())
    End Sub

    Public Sub New(execute As Action(Of Object),
                   Optional canExecute As Func(Of Object, Boolean) = Nothing)
        _execute = execute
        _canExecute = canExecute
    End Sub

    Public Function CanExecute(parameter As Object) As Boolean Implements ICommand.CanExecute
        Return _canExecute Is Nothing OrElse _canExecute(parameter)
    End Function

    Public Sub Execute(parameter As Object) Implements ICommand.Execute
        _execute?.Invoke(parameter)
    End Sub

    Public Sub RaiseCanExecuteChanged()
        RaiseEvent CanExecuteChanged(Me, EventArgs.Empty)
    End Sub

End Class
