Imports System.Runtime.InteropServices
Imports System.Windows
Imports System.Windows.Interop

''' <summary>
''' Evita que un mouse con rueda horizontal tumbe ARCO. El controlador de algunos
''' mouse manda WM_NCHITTEST con un lParam de 64 bits; WindowChrome (la barra de
''' título propia de las ventanas WPF) lo convierte con ToInt32 y lanza
''' OverflowException. Es un error de .NET Framework: se corrige el mensaje antes
''' de que llegue a WindowChrome.
''' </summary>
Public NotInheritable Class ChromeSeguro

    Private Const WM_NCHITTEST As Integer = &H84
    Private Shared _activo As Boolean

    Private Sub New()
    End Sub

    <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
    Private Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
    End Function

    ''' <summary>Protege todas las ventanas WPF, presentes y futuras. Se llama al iniciar ARCO.</summary>
    Public Shared Sub Activar()
        If _activo Then Return
        _activo = True
        EventManager.RegisterClassHandler(GetType(Window), FrameworkElement.LoadedEvent,
                                          New RoutedEventHandler(AddressOf AlCargar))
        ' Loaded no llega a los manejadores de clase si la ventana no lo usa; el primer
        ' cambio de tamaño ocurre siempre al mostrarla.
        EventManager.RegisterClassHandler(GetType(Window), FrameworkElement.SizeChangedEvent,
                                          New SizeChangedEventHandler(AddressOf AlCargar))
    End Sub

    Private Shared Sub AlCargar(sender As Object, e As RoutedEventArgs)
        Dim w = TryCast(sender, Window)
        If w Is Nothing Then Return
        Enganchar(w)
        ' WindowChrome puede engancharse durante la apertura, después de este evento.
        w.Dispatcher.BeginInvoke(Threading.DispatcherPriority.Loaded, New Action(Sub() Enganchar(w)))
    End Sub

    ''' <summary>El último hook agregado se ejecuta primero: tiene que ir después del de WindowChrome.</summary>
    Private Shared Sub Enganchar(w As Window)
        Dim hwnd = New WindowInteropHelper(w).Handle
        If hwnd = IntPtr.Zero Then Return
        Dim fuente = HwndSource.FromHwnd(hwnd)
        If fuente Is Nothing Then Return
        fuente.RemoveHook(AddressOf Filtrar)
        fuente.AddHook(AddressOf Filtrar)
    End Sub

    Private Shared Function Filtrar(hwnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr,
                                    ByRef handled As Boolean) As IntPtr
        If msg <> WM_NCHITTEST Then Return IntPtr.Zero
        Dim bueno = A32Bits(lParam.ToInt64())
        If bueno = lParam.ToInt64() Then Return IntPtr.Zero
        ' Mismo mensaje con la posición en 32 bits: responde lo que habría respondido.
        handled = True
        Return SendMessage(hwnd, msg, wParam, New IntPtr(bueno))
    End Function

    ''' <summary>Los 32 bits bajos con su signo (x e y de 16 bits cada uno).</summary>
    Public Shared Function A32Bits(valor As Long) As Long
        Dim bajo = valor And &HFFFFFFFFL
        Return If(bajo > Integer.MaxValue, bajo - &H100000000L, bajo)
    End Function

    ''' <summary>
    ''' Giro de la rueda en WM_MOUSEWHEEL (+ arriba, − abajo). No usar
    ''' CShort(... And &amp;HFFFF): VB comprueba desbordamiento y falla al bajar.
    ''' </summary>
    Public Shared Function DeltaRueda(wParam As IntPtr) As Integer
        Dim alto = CInt((wParam.ToInt64() >> 16) And &HFFFFL)
        Return If(alto > Short.MaxValue, alto - 65536, alto)
    End Function

End Class
