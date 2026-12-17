Imports System.Collections.ObjectModel
Imports System.Diagnostics
Imports System.Windows.Input

''' <summary>
''' ViewModel raíz de la ventana principal del módulo. Orquesta el catálogo
''' de pilotes, el catálogo de dados, la asignación por apoyo y los resultados.
''' Mantiene al Proyecto como fuente de verdad; todas las ediciones mutan
''' Proyecto.Elementos.Pilotes in-place.
''' </summary>
Public Class PiloteOverviewVM
    Inherits ObservableVM

    Public ReadOnly Proyecto As Proyecto
    Public ReadOnly Modelo As cPilotes

    ' WPF Binding reflexiona sobre PROPIEDADES; con campos (aun Public ReadOnly)
    ' falla silenciosamente y los ItemsSource quedan vacíos. Se exponen como
    ' ReadOnly Property para que DataGrid/ListBox las vean.
    Public ReadOnly Property TiposPilote As New ObservableCollection(Of TipoPiloteVM)
    Public ReadOnly Property TiposDado As New ObservableCollection(Of TipoDadoVM)
    Public ReadOnly Property Dados As New ObservableCollection(Of DadoVM)

    ''' <summary>Opciones de la columna "Cimentación": tipos de dado y pilas directas.</summary>
    Public ReadOnly Property OpcionesCimentacion As New ObservableCollection(Of String)

    Friend Sub RefrescarOpcionesCimentacion()
        Dim nuevas = Modelo.TiposDado.Select(Function(t) t.Nombre).Concat(
            Modelo.TiposPilote.Where(Function(t) t.EsPila()).Select(Function(t) DadoVM.PREFIJO_PILA & t.Nombre)).ToList()
        ' Un tipo que dejó de ser pila pero sigue asignado: se conserva visible.
        nuevas.AddRange(Modelo.Dados.Where(Function(d) d.EsApoyoDirecto()).
                        Select(Function(d) DadoVM.PREFIJO_PILA & d.NombreTipoPila).Distinct().Except(nuevas).ToList())
        If nuevas.SequenceEqual(OpcionesCimentacion) Then Return
        OpcionesCimentacion.Clear()
        For Each o In nuevas
            OpcionesCimentacion.Add(o)
        Next
        For Each d In Dados
            d.NotificarResultados()
        Next
    End Sub

    ''' <summary>Los dados y apoyos guardan el nombre del tipo: se actualiza al renombrarlo.</summary>
    Friend Sub RenombrarTipoPilote(previo As String, nuevo As String)
        If String.IsNullOrEmpty(previo) OrElse String.Equals(previo, nuevo) Then Return
        ' Si queda otro tipo con el nombre anterior, la referencia es de ese.
        If Modelo.BuscarTipoPilote(previo) IsNot Nothing AndAlso
           Not String.Equals(previo, nuevo, StringComparison.OrdinalIgnoreCase) Then Return
        For Each pp In Modelo.TiposDado.SelectMany(Function(t) t.Pilotes)
            If String.Equals(pp.NombreTipoPilote, previo, StringComparison.OrdinalIgnoreCase) Then pp.NombreTipoPilote = nuevo
        Next
        For Each d In Modelo.Dados
            If String.Equals(d.NombreTipoPila, previo, StringComparison.OrdinalIgnoreCase) Then d.NombreTipoPila = nuevo
        Next
        RefrescarOpcionesCimentacion()
        RecalcularYRefrescar()
    End Sub

    Private _tipoPiloteSeleccionado As TipoPiloteVM
    Private _tipoDadoSeleccionado As TipoDadoVM
    Private _dadoSeleccionado As DadoVM
    Private _vistaActiva As String = "Inicio"
    Private _mostrarCombosFueraDeSeleccion As Boolean = False
    Private _modoColorPlanta As String = "CDMin"
    Private _mostrarMallaMetrica As Boolean = True
    Private _mostrarEjesETABS As Boolean = True

    ''' <summary>
    ''' Visibilidad de la malla métrica (líneas tenues cada 1 m). Se desactiva
    ''' cuando hay ejes ETABS importados y se vuelve redundante.
    ''' </summary>
    Public Property MostrarMallaMetrica As Boolean
        Get
            Return _mostrarMallaMetrica
        End Get
        Set(value As Boolean)
            If SetProperty(_mostrarMallaMetrica, value) Then
                OnPropertyChanged(NameOf(MostrarMallaMetrica))
            End If
        End Set
    End Property

    ''' <summary>
    ''' Visibilidad de los ejes de ETABS (A, B, 1, 2, …). Independiente de que
    ''' el proyecto tenga grids — si no tiene, el flag no hace nada.
    ''' </summary>
    Public Property MostrarEjesETABS As Boolean
        Get
            Return _mostrarEjesETABS
        End Get
        Set(value As Boolean)
            If SetProperty(_mostrarEjesETABS, value) Then
                OnPropertyChanged(NameOf(MostrarEjesETABS))
            End If
        End Set
    End Property

    ''' <summary>Verdadero si el proyecto tiene al menos un GridLine ETABS.</summary>
    Public ReadOnly Property TieneEjesETABS As Boolean
        Get
            Return Proyecto IsNot Nothing AndAlso
                   Proyecto.Elementos IsNot Nothing AndAlso
                   Proyecto.Elementos.Grids IsNot Nothing AndAlso
                   Proyecto.Elementos.Grids.GridLines IsNot Nothing AndAlso
                   Proyecto.Elementos.Grids.GridLines.Count > 0
        End Get
    End Property

    ''' <summary>
    ''' Título de la ventana. Incluye el nombre del proyecto (o el archivo de
    ''' respaldo) para que el usuario identifique sin ambigüedad qué proyecto
    ''' tiene abierto. Formato: "ARCO · Pilotes — {nombre}".
    ''' </summary>
    Public ReadOnly Property TituloVentana As String
        Get
            Dim nombre As String = ""
            If Proyecto IsNot Nothing Then
                If Proyecto.Info IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(Proyecto.Info.Nombre) Then
                    nombre = Proyecto.Info.Nombre
                ElseIf Not String.IsNullOrWhiteSpace(Proyecto.Ruta) Then
                    nombre = System.IO.Path.GetFileNameWithoutExtension(Proyecto.Ruta)
                End If
            End If
            If String.IsNullOrWhiteSpace(nombre) Then
                Return "ARCO · Pilotes — Vista nueva"
            End If
            Return $"ARCO · Pilotes — {nombre}"
        End Get
    End Property

    ''' <summary>
    ''' Opciones del combo "Colorear por" de la planta de cimentación.
    ''' Las claves coinciden con lo que lee ColorDePorEstado en el code-behind:
    '''   CDMin        · Peor C/D entre TODOS los chequeos, pilotes y dado (default).
    '''   CDPilotes    · Peor C/D de los pilotes (axial, lateral, flexo-compresión).
    '''   CDDado       · Peor C/D del dado (STM, punzonamiento, ld, cuantía, combinado).
    '''   CDLateral    · Peor entre lateral geotécnico y cortante del pilote.
    '''   CDCompresion · Solo C/D compresión.
    '''   CDTraccion   · Solo C/D tracción (muchos apoyos quedarán grises por N/A).
    '''   CDSTM        · Peor C/D del modelo puntal-tensor (puntal/tensores/nodo).
    '''   PuMax        · Gradiente azul por magnitud de Pu máximo.
    '''   TipoDado     · Colores categóricos: un color distinto por NombreTipoDado.
    ''' </summary>
    Public ReadOnly Property ModosColorPlanta As New ObservableCollection(Of String) From {
        "C/D mínimo",
        "C/D pilotes",
        "C/D dado",
        "C/D lateral",
        "C/D compresión",
        "C/D tracción",
        "C/D STM",
        "Pu máximo",
        "Tipo de dado"
    }

    Public Property ModoColorPlantaLabel As String
        Get
            Return LabelDesdeClave(_modoColorPlanta)
        End Get
        Set(value As String)
            Dim nuevo = ClaveDesdeLabel(value)
            If SetProperty(_modoColorPlanta, nuevo) Then
                OnPropertyChanged(NameOf(ModoColorPlanta))
                OnPropertyChanged(NameOf(ModoColorPlantaLabel))
            End If
        End Set
    End Property

    ''' <summary>Clave interna del modo activo (CDMin / CDCompresion / CDTraccion / PuMax / TipoDado).</summary>
    Public ReadOnly Property ModoColorPlanta As String
        Get
            Return _modoColorPlanta
        End Get
    End Property

    Private Shared Function ClaveDesdeLabel(label As String) As String
        Select Case label
            Case "C/D pilotes" : Return "CDPilotes"
            Case "C/D dado" : Return "CDDado"
            Case "C/D lateral" : Return "CDLateral"
            Case "C/D compresión" : Return "CDCompresion"
            Case "C/D tracción" : Return "CDTraccion"
            Case "C/D STM" : Return "CDSTM"
            Case "Pu máximo" : Return "PuMax"
            Case "Tipo de dado" : Return "TipoDado"
            Case Else : Return "CDMin"
        End Select
    End Function

    Private Shared Function LabelDesdeClave(clave As String) As String
        Select Case clave
            Case "CDPilotes" : Return "C/D pilotes"
            Case "CDDado" : Return "C/D dado"
            Case "CDLateral" : Return "C/D lateral"
            Case "CDCompresion" : Return "C/D compresión"
            Case "CDTraccion" : Return "C/D tracción"
            Case "CDSTM" : Return "C/D STM"
            Case "PuMax" : Return "Pu máximo"
            Case "TipoDado" : Return "Tipo de dado"
            Case Else : Return "C/D mínimo"
        End Select
    End Function

    Public Sub New(proyecto As Proyecto)
        Me.Proyecto = proyecto
        Me.Modelo = proyecto.Elementos.Pilotes

        CmdNuevoTipoPilote = New RelayCommand(AddressOf NuevoTipoPilote)
        CmdBorrarTipoPilote = New RelayCommand(AddressOf BorrarTipoPilote,
                                               Function() TipoPiloteSeleccionado IsNot Nothing)
        CmdNuevoTipoDado = New RelayCommand(AddressOf NuevoTipoDado)
        CmdBorrarTipoDado = New RelayCommand(AddressOf BorrarTipoDado,
                                             Function() TipoDadoSeleccionado IsNot Nothing)
        CmdIrInicio = New RelayCommand(Sub() VistaActiva = "Inicio")
        CmdIrPilotes = New RelayCommand(Sub() VistaActiva = "Pilotes")
        CmdIrDados = New RelayCommand(Sub() VistaActiva = "Dados")
        CmdIrApoyos = New RelayCommand(Sub() VistaActiva = "Apoyos")
        CmdIrResultados = New RelayCommand(Sub() VistaActiva = "Resultados")

        CmdAplicarGeneradorRectangular = New RelayCommand(AddressOf AplicarGeneradorRectangular,
                                                           Function() TipoDadoSeleccionado IsNot Nothing)
        CmdAplicarGeneradorCircular = New RelayCommand(AddressOf AplicarGeneradorCircular,
                                                        Function() TipoDadoSeleccionado IsNot Nothing)
        CmdAplicarGeneradorPentagonal = New RelayCommand(AddressOf AplicarGeneradorPentagonal,
                                                         Function() TipoDadoSeleccionado IsNot Nothing)
        CmdAplicarGeneradorHexagonal = New RelayCommand(AddressOf AplicarGeneradorHexagonal,
                                                        Function() TipoDadoSeleccionado IsNot Nothing)
        CmdRecalcular = New RelayCommand(Sub()
                                             PiloteService.EvaluarTodos(Modelo) : STMService.EvaluarTodos(Modelo) : DadoChequeosService.EvaluarTodos(Modelo)
                                             RefrescarDadosVM()
                                             NotificarIndicadores()
                                         End Sub)

        CmdImportarETABS = New RelayCommand(AddressOf ImportarETABS)
        CmdImportarEjesETABS = New RelayCommand(AddressOf ImportarEjesETABS)
        CmdAsignarTipoDadoATodos = New RelayCommand(AddressOf AsignarTipoDadoATodos,
                                                    Function() TiposDado.Count > 0)
        CmdSeleccionarCombinaciones = New RelayCommand(AddressOf SeleccionarCombinaciones,
                                                        Function() NumCombinacionesTotal > 0)
        CmdExportarExcel = New RelayCommand(AddressOf ExportarExcel,
                                             Function() NumApoyos > 0)

        ' Cargar DESPUÉS de crear los comandos: RecargarDesdeModelo preselecciona
        ' el primer tipo de pilote/dado y esos setters reevalúan comandos. Antes
        ' se llamaba al principio y cualquier .esm con catálogo guardado lanzaba
        ' NullReferenceException al abrir el módulo.
        RecargarDesdeModelo()
        If Modelo.TiposPilote.Count = 0 Then SembrarDefaults()
    End Sub

    ' ── Navegación ────────────────────────────────────────────────

    Public Property VistaActiva As String
        Get
            Return _vistaActiva
        End Get
        Set(value As String)
            If SetProperty(_vistaActiva, value) Then
                RefrescarOpcionesCimentacion()
                OnPropertyChanged(NameOf(EsInicio))
                OnPropertyChanged(NameOf(EsPilotes))
                OnPropertyChanged(NameOf(EsDados))
                OnPropertyChanged(NameOf(EsApoyos))
                OnPropertyChanged(NameOf(EsResultados))
            End If
        End Set
    End Property

    Public ReadOnly Property EsInicio As Boolean
        Get
            Return VistaActiva = "Inicio"
        End Get
    End Property
    Public ReadOnly Property EsPilotes As Boolean
        Get
            Return VistaActiva = "Pilotes"
        End Get
    End Property
    Public ReadOnly Property EsDados As Boolean
        Get
            Return VistaActiva = "Dados"
        End Get
    End Property
    Public ReadOnly Property EsApoyos As Boolean
        Get
            Return VistaActiva = "Apoyos"
        End Get
    End Property
    Public ReadOnly Property EsResultados As Boolean
        Get
            Return VistaActiva = "Resultados"
        End Get
    End Property

    ' ── Selección ────────────────────────────────────────────────

    Public Property TipoPiloteSeleccionado As TipoPiloteVM
        Get
            Return _tipoPiloteSeleccionado
        End Get
        Set(value As TipoPiloteVM)
            If SetProperty(_tipoPiloteSeleccionado, value) Then
                CmdBorrarTipoPilote?.RaiseCanExecuteChanged()
            End If
        End Set
    End Property

    Public Property TipoDadoSeleccionado As TipoDadoVM
        Get
            Return _tipoDadoSeleccionado
        End Get
        Set(value As TipoDadoVM)
            If SetProperty(_tipoDadoSeleccionado, value) Then
                CmdBorrarTipoDado?.RaiseCanExecuteChanged()
                CmdAplicarGeneradorRectangular?.RaiseCanExecuteChanged()
                CmdAplicarGeneradorCircular?.RaiseCanExecuteChanged()
                CmdAplicarGeneradorPentagonal?.RaiseCanExecuteChanged()
                CmdAplicarGeneradorHexagonal?.RaiseCanExecuteChanged()
                OnPropertyChanged(NameOf(ErroresValidacion))
                OnPropertyChanged(NameOf(DadoEsValido))
            End If
        End Set
    End Property

    ''' <summary>
    ''' Apoyo seleccionado en la tabla de Apoyos. Al cambiar, se notifica la
    ''' propiedad CombinacionesDelSeleccionado para que el panel detalle refresque.
    ''' </summary>
    Public Property DadoSeleccionado As DadoVM
        Get
            Return _dadoSeleccionado
        End Get
        Set(value As DadoVM)
            If SetProperty(_dadoSeleccionado, value) Then
                OnPropertyChanged(NameOf(CombinacionesDelSeleccionado))
                OnPropertyChanged(NameOf(TieneApoyoSeleccionado))
                OnPropertyChanged(NameOf(TextoHeaderDetalle))
            End If
        End Set
    End Property

    Public ReadOnly Property TieneApoyoSeleccionado As Boolean
        Get
            Return _dadoSeleccionado IsNot Nothing
        End Get
    End Property

    Public ReadOnly Property TextoHeaderDetalle As String
        Get
            If _dadoSeleccionado Is Nothing Then
                Return "Combinaciones del apoyo — selecciona un apoyo para ver sus fuerzas de ETABS"
            End If
            Dim nTot = If(_dadoSeleccionado.Modelo.Combinaciones Is Nothing, 0,
                          _dadoSeleccionado.Modelo.Combinaciones.Count)
            Dim nDiseno = _dadoSeleccionado.Combinaciones.Count(Function(c) c.EstaEnSeleccionDiseno)
            Dim mostradas = If(_mostrarCombosFueraDeSeleccion, nTot, nDiseno)
            Return $"Combinaciones del apoyo {_dadoSeleccionado.JointLabel} " &
                   $"({_dadoSeleccionado.SourceType})  ·  mostrando {mostradas} de {nTot}  ·  " &
                   $"{nDiseno} seleccionadas"
        End Get
    End Property

    ''' <summary>
    ''' Cuando False (default) solo se listan las combinaciones que están en
    ''' la lista de diseño; con True se agregan también las fuera de selección
    ''' (en gris atenuado) para auditoría puntual. El usuario alterna con un
    ''' CheckBox en el header de la tabla detalle.
    ''' </summary>
    Public Property MostrarCombosFueraDeSeleccion As Boolean
        Get
            Return _mostrarCombosFueraDeSeleccion
        End Get
        Set(value As Boolean)
            If SetProperty(_mostrarCombosFueraDeSeleccion, value) Then
                OnPropertyChanged(NameOf(CombinacionesDelSeleccionado))
                OnPropertyChanged(NameOf(TextoHeaderDetalle))
            End If
        End Set
    End Property

    ''' <summary>
    ''' Filas para la tabla detalle. Por defecto se filtran las fuera de
    ''' selección (reducen ruido visual); con MostrarCombosFueraDeSeleccion=True
    ''' se listan todas y las no-seleccionadas aparecen en gris.
    ''' </summary>
    Public ReadOnly Property CombinacionesDelSeleccionado As IEnumerable(Of CombinacionConContexto)
        Get
            If _dadoSeleccionado Is Nothing Then
                Return Enumerable.Empty(Of CombinacionConContexto)()
            End If
            Dim todas = _dadoSeleccionado.Combinaciones
            If _mostrarCombosFueraDeSeleccion Then Return todas
            Return todas.Where(Function(c) c.EstaEnSeleccionDiseno).ToList()
        End Get
    End Property

    ' ── Resumen general (card de inicio) ─────────────────────────

    Public ReadOnly Property NumTiposPilote As Integer
        Get
            Return TiposPilote.Count
        End Get
    End Property
    Public ReadOnly Property NumTiposDado As Integer
        Get
            Return TiposDado.Count
        End Get
    End Property
    Public ReadOnly Property NumApoyos As Integer
        Get
            Return Modelo.Dados.Count
        End Get
    End Property
    Public ReadOnly Property NumApoyosCumplen As Integer
        Get
            ' VB.NET: List(Of T).Count es Property sin parámetros, no acepta
            ' lambda; se usa Where+Count() (feedback_vbnet_count_lambda).
            Return Modelo.Dados.Where(Function(d) PiloteVeredictoService.Cumple(d)).Count()
        End Get
    End Property
    Public ReadOnly Property PorcentajeCumplimiento As Double
        Get
            If Modelo.Dados.Count = 0 Then Return 0
            Return 100.0 * NumApoyosCumplen / Modelo.Dados.Count
        End Get
    End Property

    ''' <summary>
    ''' Apoyos con al menos uno de los 4 chequeos activos por debajo del umbral
    ''' 0.90 (rojo). Incluye el chequeo estructural axial además del geotécnico.
    ''' </summary>
    Public ReadOnly Property NumNoCumplen As Integer
        Get
            Return Modelo.Dados.Where(Function(d) PiloteVeredictoService.NoCumple(d)).Count()
        End Get
    End Property


    ''' <summary>Apoyos a los que les falta información para revisarlos completos.</summary>
    Public ReadOnly Property NumPendientes As Integer
        Get
            Return Modelo.Dados.Where(Function(d) PiloteVeredictoService.Pendiente(d)).Count()
        End Get
    End Property

    ''' <summary>Qué falta en el proyecto ("" = nada): franja de aviso de Apoyos y Resultados.</summary>
    Public ReadOnly Property TextoPendientes As String
        Get
            Dim n = Modelo.Dados.Where(Function(d) Not String.IsNullOrEmpty(d.MotivoPendiente)).Count()
            If n = 0 Then Return ""
            Dim motivos = Modelo.Dados.Where(Function(d) Not String.IsNullOrEmpty(d.MotivoPendiente)).
                SelectMany(Function(d) d.MotivoPendiente.Split({" · "}, StringSplitOptions.RemoveEmptyEntries)).Distinct()
            Return $"{n} apoyo(s) sin revisión completa. Falta: {String.Join("; ", motivos)}."
        End Get
    End Property

    Public ReadOnly Property HayPendientes As Boolean
        Get
            Return TextoPendientes <> ""
        End Get
    End Property

    ''' <summary>Apoyos sin dado ni pila asignados (no calculados).</summary>
    Public ReadOnly Property NumSinTipo As Integer
        Get
            Return Modelo.Dados.Where(Function(d) Not d.TieneCimentacion()).Count()
        End Get
    End Property

    ''' <summary>
    ''' Top 10 apoyos más críticos: menor C/D entre TODOS los chequeos (pilotes
    ''' y dado). Antes ordenaba solo por C/D de compresión geotécnica.
    ''' </summary>
    Public ReadOnly Property Top10Criticos As List(Of DadoVM)
        Get
            Return Dados.
                Where(Function(d) d.PeorCD > 0).
                OrderBy(Function(d) d.PeorCD).
                Take(10).
                ToList()
        End Get
    End Property

    ' ── Validación del dado seleccionado ─────────────────────────

    Public ReadOnly Property ErroresValidacion As List(Of String)
        Get
            If TipoDadoSeleccionado Is Nothing Then Return New List(Of String)
            Return PiloteService.ValidarGeometria(TipoDadoSeleccionado.Modelo, Modelo)
        End Get
    End Property

    Public ReadOnly Property DadoEsValido As Boolean
        Get
            Return ErroresValidacion.Count = 0
        End Get
    End Property

    ' ── Comandos ─────────────────────────────────────────────────

    Public ReadOnly Property CmdNuevoTipoPilote As RelayCommand
    Public ReadOnly Property CmdBorrarTipoPilote As RelayCommand
    Public ReadOnly Property CmdNuevoTipoDado As RelayCommand
    Public ReadOnly Property CmdBorrarTipoDado As RelayCommand
    Public ReadOnly Property CmdIrInicio As RelayCommand
    Public ReadOnly Property CmdIrPilotes As RelayCommand
    Public ReadOnly Property CmdIrDados As RelayCommand
    Public ReadOnly Property CmdIrApoyos As RelayCommand
    Public ReadOnly Property CmdIrResultados As RelayCommand
    Public ReadOnly Property CmdAplicarGeneradorRectangular As RelayCommand
    Public ReadOnly Property CmdAplicarGeneradorCircular As RelayCommand
    Public ReadOnly Property CmdAplicarGeneradorPentagonal As RelayCommand
    Public ReadOnly Property CmdAplicarGeneradorHexagonal As RelayCommand
    Public ReadOnly Property CmdRecalcular As RelayCommand
    Public ReadOnly Property CmdImportarETABS As RelayCommand
    Public ReadOnly Property CmdImportarEjesETABS As RelayCommand
    Public ReadOnly Property CmdAsignarTipoDadoATodos As RelayCommand
    Public ReadOnly Property CmdSeleccionarCombinaciones As RelayCommand
    Public ReadOnly Property CmdExportarExcel As RelayCommand

    ' ── Deshacer (Ctrl+Z): giros, posición y grupos ──────────────

    Public ReadOnly Property Historial As New PilotesHistorial()

    Public ReadOnly Property PuedeDeshacer As Boolean
        Get
            Return Historial.PuedeDeshacer
        End Get
    End Property

    Public ReadOnly Property TextoDeshacer As String
        Get
            Return If(Historial.PuedeDeshacer, "Deshacer: " & Historial.ProximaDescripcion, "Deshacer")
        End Get
    End Property

    ''' <summary>Foto del estado ANTES de un cambio de disposición.</summary>
    Friend Sub RegistrarDeshacer(descripcion As String)
        Historial.Registrar(Modelo, descripcion)
        NotificarHistorial()
    End Sub

    Private Sub NotificarHistorial()
        OnPropertyChanged(NameOf(PuedeDeshacer))
        OnPropertyChanged(NameOf(TextoDeshacer))
    End Sub

    ''' <summary>
    ''' Deshace el último giro, cambio de posición o agrupación. Devuelve qué
    ''' se deshizo, o Nothing si no había nada.
    ''' </summary>
    Public Function Deshacer() As String
        Dim seleccionado = DadoSeleccionado?.Modelo
        Dim desc = Historial.Deshacer(Modelo)
        If desc Is Nothing Then Return Nothing
        RefrescarDadosVM()
        RecalcularYRefrescar()
        If seleccionado IsNot Nothing Then DadoSeleccionado = Dados.FirstOrDefault(Function(x) x.Modelo Is seleccionado)
        OnPropertyChanged(NameOf(NumApoyos))
        OnPropertyChanged(NameOf(CombinacionesDelSeleccionado))
        OnPropertyChanged(NameOf(TextoHeaderDetalle))
        NotificarHistorial()
        Return desc
    End Function

    Private Shared Function Rotulo(dados As IEnumerable(Of Dado)) As String
        Dim l = dados.ToList()
        If l.Count = 1 Then Return l(0).EtiquetaApoyos()
        Return $"{l.Count} apoyos"
    End Function

    ''' <summary>
    ''' Asigna un tipo de dado o una pila directa ("Pila · X") a varios apoyos
    ''' con un solo recálculo.
    ''' </summary>
    Public Sub AsignarCimentacion(dados As IEnumerable(Of Dado), opcion As String)
        If dados Is Nothing OrElse String.IsNullOrEmpty(opcion) Then Return
        Dim lista = dados.ToList()
        If lista.Count = 0 Then Return
        RegistrarDeshacer("cimentación de " & Rotulo(lista))
        For Each d In lista
            DadoVM.Asignar(d, opcion)
            VMDe(d)?.NotificarAngulos()
        Next
        RecalcularYRefrescar()
    End Sub

    ' ── Rotación de dados ─────────────────────────────────────────

    ''' <summary>
    ''' Recalcula todos los dados (pilotes, STM, chequeos) SIN reconstruir la
    ''' colección Dados: la grilla conserva la fila seleccionada y la edición.
    ''' </summary>
    Friend Sub RecalcularYRefrescar()
        PiloteService.EvaluarTodos(Modelo) : STMService.EvaluarTodos(Modelo) : DadoChequeosService.EvaluarTodos(Modelo)
        For Each dvm In Dados
            dvm.NotificarResultados()
        Next
        NotificarIndicadores()
    End Sub

    ' ── Criterio del nodo superior (columna sobre el dado) ────────
    Public ReadOnly Property CriteriosNodoSuperior As String() =
        {"Con confinamiento √(A2/A1) — C.10.14", "Solo el área de la columna"}

    ''' <summary>El que entra al veredicto. Al cambiarlo se recalculan todos los apoyos.</summary>
    Public Property CriterioNodoSuperior As Integer
        Get
            Return If(Modelo.NodoSuperiorSinConfinar, 1, 0)
        End Get
        Set(value As Integer)
            If value < 0 OrElse (value = 1) = Modelo.NodoSuperiorSinConfinar Then Return
            Modelo.NodoSuperiorSinConfinar = (value = 1)
            OnPropertyChanged()
            RecalcularYRefrescar()
        End Set
    End Property

    ''' <summary>Los resultados guardados son de una versión anterior: franja de advertencia.</summary>
    Public ReadOnly Property ResultadosDesactualizados As Boolean
        Get
            Return Modelo.ResultadosDesactualizados()
        End Get
    End Property

    Private Sub NotificarIndicadores()
        OnPropertyChanged(NameOf(ResultadosDesactualizados))
        OnPropertyChanged(NameOf(NumApoyosCumplen))
        OnPropertyChanged(NameOf(NumNoCumplen))
        OnPropertyChanged(NameOf(NumPendientes))
        OnPropertyChanged(NameOf(TextoPendientes))
        OnPropertyChanged(NameOf(HayPendientes))
        OnPropertyChanged(NameOf(NumSinTipo))
        OnPropertyChanged(NameOf(PorcentajeCumplimiento))
        OnPropertyChanged(NameOf(Top10Criticos))
    End Sub

    ''' <summary>Gira el dado del apoyo delta grados (antihorario).</summary>
    Public Sub GirarDado(dvm As DadoVM, delta As Double)
        If dvm Is Nothing Then Return
        dvm.AnguloPlanta = dvm.AnguloPlanta + delta
    End Sub

    ''' <summary>DadoVM de un apoyo del modelo (Nothing si ya no está en la lista).</summary>
    Public Function VMDe(d As Dado) As DadoVM
        Return Dados.FirstOrDefault(Function(x) x.Modelo Is d)
    End Function

    ''' <summary>
    ''' Cambia el giro de varios dados con UN solo recálculo (la planta los
    ''' gira en bloque). nuevoAngulo recibe el ángulo actual y da el nuevo.
    ''' </summary>
    Public Sub CambiarAngulos(dados As IEnumerable(Of Dado), nuevoAngulo As Func(Of Dado, Double))
        If dados Is Nothing OrElse nuevoAngulo Is Nothing Then Return
        Dim cambios = dados.ToList().
            Select(Function(d) New With {.D = d, .A = DadoVM.NormalizarAngulo(nuevoAngulo(d))}).
            Where(Function(x) x.A <> x.D.AnguloPlanta).ToList()
        If cambios.Count = 0 Then Return
        RegistrarDeshacer("giro de " & Rotulo(cambios.Select(Function(x) x.D)))
        For Each x In cambios
            x.D.AnguloPlanta = x.A
            VMDe(x.D)?.NotificarAngulos()
        Next
        RecalcularYRefrescar()
    End Sub

    Public Sub GirarDados(dados As IEnumerable(Of Dado), delta As Double)
        CambiarAngulos(dados, Function(d) d.AnguloPlanta + delta)
    End Sub

    Public Sub FijarAnguloDados(dados As IEnumerable(Of Dado), angulo As Double)
        CambiarAngulos(dados, Function(d) angulo)
    End Sub

    Public Sub AlinearDadosConColumna(dados As IEnumerable(Of Dado))
        CambiarAngulos(dados, Function(d) d.AnguloColumna)
    End Sub

    ' ── Posición del dado respecto a sus apoyos ──────────────────

    Private Sub CambiarPosicion(dados As IEnumerable(Of Dado), accion As Action(Of Dado))
        If dados Is Nothing Then Return
        Dim lista = dados.ToList()
        If lista.Count = 0 Then Return
        RegistrarDeshacer("posición de " & Rotulo(lista))
        For Each d In lista
            accion(d)
            VMDe(d)?.NotificarAngulos()
        Next
        RecalcularYRefrescar()
    End Sub

    ''' <summary>Centroide de pilotes del dado sobre el centroide de sus columnas.</summary>
    Public Sub CentrarDadosEnApoyos(dados As IEnumerable(Of Dado))
        CambiarPosicion(dados, Sub(d) d.ModoInsercion = eInsercionDado.CentradoEnApoyos)
    End Sub

    ''' <summary>Vuelve al punto de inserción del tipo de dado (ColumnaX/Y).</summary>
    Public Sub UsarPosicionDelTipo(dados As IEnumerable(Of Dado))
        CambiarPosicion(dados, Sub(d) d.ModoInsercion = eInsercionDado.SegunTipo)
    End Sub

    ''' <summary>Coloca el centroide de pilotes del dado en (x, y) globales [m].</summary>
    Public Sub PosicionarDado(d As Dado, x As Double, y As Double)
        CambiarPosicion({d}, Sub(dd)
                                 dd.ModoInsercion = eInsercionDado.Manual
                                 dd.CentroManual_X = x
                                 dd.CentroManual_Y = y
                             End Sub)
    End Sub

    ''' <summary>Pone el dado con los mismos ejes que su columna.</summary>
    Public Sub AlinearDadoConColumna(dvm As DadoVM)
        If dvm Is Nothing Then Return
        dvm.AnguloPlanta = dvm.AnguloColumna
    End Sub

    ''' <summary>
    ''' Copia el ángulo del dado de dvm a todos los apoyos con el mismo tipo de
    ''' dado. Devuelve cuántos cambiaron. Un solo recálculo al final.
    ''' </summary>
    Public Function AplicarAnguloAMismoTipo(dvm As DadoVM) As Integer
        If dvm Is Nothing OrElse String.IsNullOrEmpty(dvm.NombreTipoDado) Then Return 0
        RegistrarDeshacer($"giro del tipo {dvm.NombreTipoDado}")
        Dim n = 0
        For Each otro In Dados
            If otro Is dvm Then Continue For
            If Not String.Equals(otro.NombreTipoDado, dvm.NombreTipoDado, StringComparison.OrdinalIgnoreCase) Then Continue For
            If otro.Modelo.AnguloPlanta <> dvm.Modelo.AnguloPlanta Then
                otro.Modelo.AnguloPlanta = dvm.Modelo.AnguloPlanta
                otro.NotificarAngulos()
                n += 1
            End If
        Next
        If n > 0 Then RecalcularYRefrescar() Else Historial.DescartarUltima() : NotificarHistorial()
        Return n
    End Function

    ''' <summary>
    ''' Lee la orientación de las columnas desde el módulo de Columnas (por
    ''' coordenadas). soloVacios = no pisar ángulos puestos a mano.
    ''' </summary>
    Public Function LeerOrientacionColumnas(soloVacios As Boolean) As Integer
        RegistrarDeshacer("orientación de columnas")
        Dim n = PiloteImportService.LeerOrientacionColumnas(Proyecto, Modelo, soloVacios)
        If n = 0 Then Historial.DescartarUltima() : NotificarHistorial()
        For Each dvm In Dados
            dvm.NotificarAngulos()
        Next
        If n > 0 Then RecalcularYRefrescar()
        Return n
    End Function

    ' ── Dado combinado (varios apoyos en un dado) ─────────────────

    ''' <summary>
    ''' Agrupa los apoyos en el dado de "principal" (su tipo de dado, giro y
    ''' punto de inserción se conservan). Recalcula y reconstruye la tabla.
    ''' </summary>
    Public Sub AgruparApoyos(principal As DadoVM, otros As IEnumerable(Of DadoVM))
        If principal Is Nothing OrElse otros Is Nothing Then Return
        Dim lista = otros.Where(Function(o) o IsNot principal).Select(Function(o) o.Modelo).ToList()
        If lista.Count = 0 Then Return
        RegistrarDeshacer("agrupar " & principal.Modelo.EtiquetaApoyos() & " + " & Rotulo(lista))
        DadoCombinadoService.Agrupar(Modelo, principal.Modelo, lista)
        TrasCambioDeGrupos(principal.Modelo)
    End Sub

    ''' <summary>Devuelve cada apoyo agrupado a su propio dado.</summary>
    Public Sub DesagruparApoyos(dvm As DadoVM)
        If dvm Is Nothing OrElse Not dvm.EsCombinado Then Return
        RegistrarDeshacer("desagrupar " & dvm.Modelo.EtiquetaApoyos())
        DadoCombinadoService.Desagrupar(Modelo, dvm.Modelo)
        TrasCambioDeGrupos(dvm.Modelo)
    End Sub

    ''' <summary>Aplica una lista de grupos (el primero de cada uno es el principal).</summary>
    Public Sub AplicarGrupos(grupos As IEnumerable(Of List(Of Dado)))
        Dim ultimo As Dado = Nothing
        Dim validos = grupos.Where(Function(g) g IsNot Nothing AndAlso g.Count >= 2).ToList()
        If validos.Count = 0 Then Return
        RegistrarDeshacer($"agrupar {validos.Count} dado(s) sugerido(s)")
        For Each g In validos
            DadoCombinadoService.Agrupar(Modelo, g(0), g.Skip(1))
            ultimo = g(0)
        Next
        If ultimo IsNot Nothing Then TrasCambioDeGrupos(ultimo)
    End Sub

    Private Sub TrasCambioDeGrupos(seleccionar As Dado)
        RefrescarDadosVM()
        RecalcularYRefrescar()
        DadoSeleccionado = Dados.FirstOrDefault(Function(x) x.Modelo Is seleccionar)
        OnPropertyChanged(NameOf(NumApoyos))
        OnPropertyChanged(NameOf(CombinacionesDelSeleccionado))
        OnPropertyChanged(NameOf(TextoHeaderDetalle))
    End Sub

    ' ── Selección de combinaciones ──────────────────────────────

    Public ReadOnly Property NumCombinacionesTotal As Integer
        Get
            Return If(Modelo.Lista_Combinaciones Is Nothing, 0, Modelo.Lista_Combinaciones.Count)
        End Get
    End Property

    Public ReadOnly Property NumCombinacionesSeleccionadas As Integer
        Get
            Return If(Modelo.ListA_Combinaciones_Design Is Nothing, 0, Modelo.ListA_Combinaciones_Design.Count)
        End Get
    End Property

    ''' <summary>"X / Y combos" para el chip del toolbar.</summary>
    Public ReadOnly Property TextoCombinaciones As String
        Get
            If NumCombinacionesTotal = 0 Then Return "Sin combinaciones"
            If Not Modelo.TieneFamilias() Then Return "Clasificar combinaciones"
            Return $"Servicio {Modelo.Familias.Servicio().Count} · Diseño {Modelo.Familias.Diseno().Count} · Tracción {Modelo.Familias.Traccion.Count}"
        End Get
    End Property

    ''' <summary>True si hay combinaciones importadas y no están clasificadas en servicio y diseño.</summary>
    Public ReadOnly Property RequiereSeleccionDeCombos As Boolean
        Get
            Return NumCombinacionesTotal > 0 AndAlso Not Modelo.TieneFamilias()
        End Get
    End Property

    ''' <summary>
    ''' Abre el dialog para elegir combinaciones; al confirmar, guarda la
    ''' selección en el modelo y re-evalúa todos los dados.
    ''' </summary>
    Private Sub SeleccionarCombinaciones()
        If Modelo.Lista_Combinaciones Is Nothing OrElse Modelo.Lista_Combinaciones.Count = 0 Then
            System.Windows.MessageBox.Show(
                "No hay combinaciones cargadas. Importa primero un modelo de ETABS.",
                "Combinaciones de diseño", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information)
            Return
        End If

        If Not PedirFamilias() Then Return
        PiloteService.EvaluarTodos(Modelo) : STMService.EvaluarTodos(Modelo) : DadoChequeosService.EvaluarTodos(Modelo)
        RefrescarDadosVM()
        NotificarIndicadores()
        OnPropertyChanged(NameOf(CombinacionesDelSeleccionado))
        OnPropertyChanged(NameOf(TextoHeaderDetalle))
    End Sub

    ''' <summary>Diálogo de familias, el mismo de Pilas. True si se confirmó.</summary>
    Private Function PedirFamilias() As Boolean
        Dim pilas = Proyecto?.Elementos?.Pilas?.Familias()
        Dim duena = System.Windows.Application.Current?.Windows.OfType(Of System.Windows.Window) _
                     .FirstOrDefault(Function(w) w.IsActive)
        Dim r = FamiliasCombinacionesDialog.Pedir(duena, Modelo.Lista_Combinaciones, Modelo.Familias, pilas, "Pilas")
        If r Is Nothing Then Return False
        Modelo.AplicarFamilias(r)
        OnPropertyChanged(NameOf(NumCombinacionesSeleccionadas))
        OnPropertyChanged(NameOf(TextoCombinaciones))
        OnPropertyChanged(NameOf(RequiereSeleccionDeCombos))
        Return True
    End Function

    ''' <summary>
    ''' Abre un OpenFileDialog, delega la lectura a PiloteImportService y
    ''' actualiza la UI. No bloquea el hilo — el OpenFileDialog es modal.
    ''' </summary>
    Private Sub ImportarETABS()
        Dim ofd As New Microsoft.Win32.OpenFileDialog() With {
            .Filter = "Excel ETABS (*.xlsx;*.xls)|*.xlsx;*.xls|Todos los archivos (*.*)|*.*",
            .Title = "Importar apoyos desde ETABS"
        }
        If ofd.ShowDialog() <> True Then Return

        Dim r = PiloteImportService.Importar(Modelo, ofd.FileName, proyecto:=Proyecto)

        If Not r.Exito Then
            System.Windows.MessageBox.Show(
                "No se pudo importar:" & vbCrLf & vbCrLf & r.ErrorFatal,
                "Importación ETABS", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning)
            Return
        End If

        ' Paso crítico post-importación: elegir qué combinaciones participan
        ' del análisis. Sin esto, mezclar servicio y último distorsiona el
        ' Pu_max contra Q_admisible. Se abre el selector automáticamente.
        OnPropertyChanged(NameOf(NumCombinacionesTotal))
        OnPropertyChanged(NameOf(NumCombinacionesSeleccionadas))
        OnPropertyChanged(NameOf(TextoCombinaciones))
        OnPropertyChanged(NameOf(TieneEjesETABS))     ' La importación pudo traer grids nuevos.

        ' Orientación de las columnas desde el módulo de Columnas (si está
        ' cargado). No pisa ángulos puestos a mano; el dado queda en 0°.
        PiloteImportService.LeerOrientacionColumnas(Proyecto, Modelo, soloVacios:=True)

        ' Se proponen por nombre y el ingeniero las valida. Si cancela, queda el
        ' aviso "clasificar combinaciones".
        If NumCombinacionesTotal > 0 AndAlso Not Modelo.TieneFamilias() Then PedirFamilias()
        OnPropertyChanged(NameOf(RequiereSeleccionDeCombos))

        ' Si por cualquier motivo no quedó ningún TipoDado (proyecto viejo sin
        ' seed de defaults, catálogo borrado, etc.), creamos uno rectangular
        ' con 4 pilotes para que la auto-asignación de abajo tenga algo. Es
        ' la única forma de que el usuario vea números al abrir por primera
        ' vez — editable en la vista Dados.
        If TiposPilote.Count = 0 Then
            SembrarDefaults()
        ElseIf TiposDado.Count = 0 Then
            Dim nombrePilote = TiposPilote.First().Nombre
            Dim d As New TipoDado With {
                .Nombre = "D1",
                .Descripcion = "Dado default creado automáticamente al importar",
                .Espesor = 0.9,
                .Recubrimiento = 0.075,
                .Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6),
                .Pilotes = PiloteService.GenerarLayoutRectangular(2, 2, 1.8, nombrePilote)
            }
            Modelo.TiposDado.Add(d)
            TiposDado.Add(New TipoDadoVM(d))
            If TipoDadoSeleccionado Is Nothing Then TipoDadoSeleccionado = TiposDado.First()
            OnPropertyChanged(NameOf(NumTiposDado))
        End If

        ' Auto-asignar un TipoDado default a los apoyos sin tipo para que el
        ' usuario vea C/D inmediatamente después de importar.
        Dim nAutoAsignados As Integer = 0
        If TiposDado.Count > 0 Then
            Dim tdDefault As TipoDado = If(TipoDadoSeleccionado?.Modelo, TiposDado.First().Modelo)
            For Each d In Modelo.Dados
                If d.AsignacionManual Then Continue For
                If Not d.TieneCimentacion() Then
                    d.NombreTipoDado = tdDefault.Nombre
                    nAutoAsignados += 1
                End If
            Next
            PiloteService.EvaluarTodos(Modelo) : STMService.EvaluarTodos(Modelo) : DadoChequeosService.EvaluarTodos(Modelo)
        End If

        ' Las fotos de deshacer apuntan a los apoyos de antes de importar.
        Historial.Limpiar() : NotificarHistorial()
        RefrescarDadosVM()
        OnPropertyChanged(NameOf(NumApoyos))
        OnPropertyChanged(NameOf(NumApoyosCumplen))
        OnPropertyChanged(NameOf(NumNoCumplen))
        OnPropertyChanged(NameOf(NumSinTipo))
        OnPropertyChanged(NameOf(PorcentajeCumplimiento))
        OnPropertyChanged(NameOf(Top10Criticos))
        ' Antes de importar no había combinaciones ni apoyos: los comandos que
        ' dependen de eso arrancaron deshabilitados y hay que reevaluarlos.
        CmdSeleccionarCombinaciones.RaiseCanExecuteChanged()
        CmdExportarExcel.RaiseCanExecuteChanged()
        CmdAsignarTipoDadoATodos.RaiseCanExecuteChanged()

        Dim mensaje = $"✓ Importación correcta." & vbCrLf & vbCrLf &
                      $"Apoyos detectados: {r.Total}" & vbCrLf &
                      $"   · Frame (Joint Reactions):  {r.FrameCount}" & vbCrLf &
                      $"   · Pier (Pier Forces Bottom): {r.PierCount}" & vbCrLf &
                      $"   · Nuevos: {r.Nuevos}   · Actualizados: {r.Actualizados}" & vbCrLf &
                      $"Combinaciones de carga: {r.TotalCombinaciones}"

        If nAutoAsignados > 0 Then
            mensaje &= vbCrLf & vbCrLf &
                       $"✓ Se auto-asignó el dado '{TiposDado.First().Nombre}' a {nAutoAsignados} " &
                       "apoyos y se calcularon las C/D."
        End If

        If r.NotasInformativas IsNot Nothing AndAlso r.NotasInformativas.Count > 0 Then
            mensaje &= vbCrLf & vbCrLf & "Notas:" & vbCrLf &
                      String.Join(vbCrLf, r.NotasInformativas.Select(Function(n) "• " & n))
        End If

        mensaje &= vbCrLf & vbCrLf &
                   "► Siguiente paso: haz clic en 'Ver dashboard de resultados' en la " &
                   "barra superior, o entra a la pestaña 'Resultados' del rail izquierdo."

        System.Windows.MessageBox.Show(
            mensaje, "Importación ETABS", System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information)

        ' Saltamos directo a Resultados para que el usuario vea el dashboard
        ' calculado de inmediato. Si quiere revisar apoyo por apoyo, el rail
        ' tiene la pestaña Apoyos al lado.
        VistaActiva = "Resultados"
    End Sub

    ''' <summary>
    ''' Lee SOLO la hoja de Grid Lines de un Excel ETABS y la vuelca en
    ''' Proyecto.Elementos.Grids.GridLines. Pensado para usuarios que ya
    ''' importaron apoyos y necesitan agregar los ejes de referencia sin
    ''' re-ejecutar la importación completa (que reemplazaría combos).
    ''' </summary>
    Private Sub ImportarEjesETABS()
        Dim ofd As New Microsoft.Win32.OpenFileDialog() With {
            .Filter = "Excel ETABS (*.xlsx;*.xls)|*.xlsx;*.xls|Todos los archivos (*.*)|*.*",
            .Title = "Importar ejes estructurales (Grid Lines) desde ETABS"
        }
        If ofd.ShowDialog() <> True Then Return
        If Proyecto Is Nothing Then Return

        Try
            Dim hojas = Funciones_00_Varias.ObtenerHojasExcel(ofd.FileName)
            Dim hGrids = Funciones_00_Varias.ResolverNombreHoja(hojas,
                                                                 "Grid Definitions - Grid Lines",
                                                                 "Grid Lines")
            If String.IsNullOrEmpty(hGrids) Then
                System.Windows.MessageBox.Show(
                    "El archivo no contiene la hoja 'Grid Definitions - Grid Lines' ni 'Grid Lines'." &
                    vbCrLf & vbCrLf &
                    "Verifica que al exportar desde ETABS hayas incluido la tabla de ejes.",
                    "Importar ejes", System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning)
                Return
            End If

            Dim tabla = Funciones_00_Varias.LeerHojaExcel(ofd.FileName, hGrids)
            Dim ejes = Funciones_00_Varias.DataTableToGridLines(tabla)
            If ejes Is Nothing OrElse ejes.Count = 0 Then
                System.Windows.MessageBox.Show(
                    "No se detectaron ejes en la hoja '" & hGrids & "'.",
                    "Importar ejes", System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning)
                Return
            End If

            Proyecto.Elementos.Grids.GridLines = ejes
            OnPropertyChanged(NameOf(TieneEjesETABS))

            System.Windows.MessageBox.Show(
                $"Se importaron {ejes.Count} ejes estructurales." & vbCrLf & vbCrLf &
                "Actívalos con el toggle 'Ejes ETABS' sobre la planta.",
                "Importar ejes", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information)
        Catch ex As Exception
            Logger.Error(ex, "PiloteOverviewVM.ImportarEjesETABS", ofd.FileName)
            System.Windows.MessageBox.Show(
                "No se pudieron importar los ejes:" & vbCrLf & vbCrLf & ex.Message,
                "Importar ejes", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error)
        End Try
    End Sub

    ''' <summary>
    ''' Abre SaveFileDialog y delega la exportación a PiloteReporteExcelService.
    ''' Muestra un resumen al usuario y, si fue exitoso, ofrece abrir el archivo
    ''' con Excel inmediatamente. Toda la lógica de armado del libro vive en el
    ''' servicio — aquí sólo UI y manejo de errores.
    ''' </summary>
    Private Sub ExportarExcel()
        If Modelo.ResultadosDesactualizados() AndAlso
           System.Windows.MessageBox.Show(
               "Estos resultados son de una versión anterior del cálculo y no se han actualizado." & vbCrLf & vbCrLf &
               "¿Exportar de todas formas?", "Resultados de una versión anterior",
               System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning,
               System.Windows.MessageBoxResult.No) <> System.Windows.MessageBoxResult.Yes Then Return
        Dim nombreDefault As String
        If Proyecto IsNot Nothing AndAlso Proyecto.Info IsNot Nothing AndAlso
           Not String.IsNullOrWhiteSpace(Proyecto.Info.Nombre) Then
            nombreDefault = $"ARCO_Pilotes_{SanearNombre(Proyecto.Info.Nombre)}_{DateTime.Now:yyyyMMdd}"
        Else
            nombreDefault = $"ARCO_Pilotes_{DateTime.Now:yyyyMMdd}"
        End If

        Dim sfd As New Microsoft.Win32.SaveFileDialog() With {
            .Filter = "Libro Excel (*.xlsx)|*.xlsx",
            .FileName = nombreDefault,
            .Title = "Exportar reporte de pilotes a Excel"
        }
        If sfd.ShowDialog() <> True Then Return

        Dim r = PiloteReporteExcelService.Exportar(Modelo, Proyecto, sfd.FileName)
        If Not r.Exito Then
            System.Windows.MessageBox.Show(
                "No se pudo generar el reporte:" & vbCrLf & vbCrLf & r.Mensaje,
                "Exportar a Excel", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error)
            Return
        End If

        Dim respuesta = System.Windows.MessageBox.Show(
            $"{r.Mensaje}" & vbCrLf & vbCrLf &
            $"Ruta: {r.Ruta}" & vbCrLf & vbCrLf &
            "¿Quieres abrir el archivo ahora?",
            "Exportar a Excel", System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Information)
        If respuesta = System.Windows.MessageBoxResult.Yes Then
            Try
                Process.Start(New ProcessStartInfo(r.Ruta) With {.UseShellExecute = True})
            Catch ex As Exception
                Logger.Warning("PiloteOverviewVM.ExportarExcel",
                               "No se pudo abrir el archivo: " & ex.Message)
            End Try
        End If
    End Sub

    ''' <summary>Elimina caracteres inválidos para un nombre de archivo.</summary>
    Private Shared Function SanearNombre(nombre As String) As String
        If String.IsNullOrEmpty(nombre) Then Return ""
        For Each ch In IO.Path.GetInvalidFileNameChars()
            nombre = nombre.Replace(ch, "_"c)
        Next
        Return nombre.Trim()
    End Function

    ''' <summary>
    ''' Asigna el TipoDado seleccionado (o el primero disponible) a TODOS
    ''' los apoyos que aún no tengan uno, respetando AsignacionManual=True.
    ''' Útil para arrancar: tras importar se asigna un dado default y luego
    ''' se refinan los que lo ameriten.
    ''' </summary>
    Private Sub AsignarTipoDadoATodos()
        If TiposDado.Count = 0 Then Return
        Dim td = TipoDadoSeleccionado
        If td Is Nothing Then td = TiposDado.First()

        RegistrarDeshacer("asignación del dado " & td.Nombre)
        Dim n = 0
        For Each d In Modelo.Dados
            If d.AsignacionManual Then Continue For
            If Not d.TieneCimentacion() Then
                d.NombreTipoDado = td.Nombre
                n += 1
            End If
        Next

        PiloteService.EvaluarTodos(Modelo) : STMService.EvaluarTodos(Modelo) : DadoChequeosService.EvaluarTodos(Modelo)
        RefrescarDadosVM()
        OnPropertyChanged(NameOf(NumApoyosCumplen))
        OnPropertyChanged(NameOf(NumNoCumplen))
        OnPropertyChanged(NameOf(NumSinTipo))
        OnPropertyChanged(NameOf(PorcentajeCumplimiento))
        OnPropertyChanged(NameOf(Top10Criticos))

        System.Windows.MessageBox.Show(
            $"Se asignaron {n} apoyos sin tipo al dado '{td.Nombre}'.",
            "Asignación masiva", System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information)
    End Sub

    Private Sub RefrescarDadosVM()
        RefrescarOpcionesCimentacion()
        Dados.Clear()
        For Each d In Modelo.Dados
            Dados.Add(New DadoVM(d, Me))
        Next
    End Sub

    Private Sub NuevoTipoPilote()
        Dim nombre = NombreUnico("PP", Modelo.TiposPilote.Select(Function(x) x.Nombre))
        Dim t As New TipoPilote With {
            .Nombre = nombre,
            .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6,
            .Longitud = 12.0,
            .Qc_Admisible = 1500,
            .Qt_Admisible = 0,
            .RefuerzoPorDefinir = True
        }
        Modelo.TiposPilote.Add(t)
        Dim vm As New TipoPiloteVM(t, Me)
        TiposPilote.Add(vm)
        TipoPiloteSeleccionado = vm
        OnPropertyChanged(NameOf(NumTiposPilote))
    End Sub

    Private Sub BorrarTipoPilote()
        If TipoPiloteSeleccionado Is Nothing Then Return
        Modelo.TiposPilote.Remove(TipoPiloteSeleccionado.Modelo)
        TiposPilote.Remove(TipoPiloteSeleccionado)
        TipoPiloteSeleccionado = TiposPilote.FirstOrDefault()
        OnPropertyChanged(NameOf(NumTiposPilote))
        RefrescarOpcionesCimentacion()
        RecalcularYRefrescar()
    End Sub

    Private Sub NuevoTipoDado()
        Dim nombre = NombreUnico("D", Modelo.TiposDado.Select(Function(x) x.Nombre))
        Dim t As New TipoDado With {
            .Nombre = nombre,
            .Espesor = 0.8,
            .Recubrimiento = 0.075,
            .Poligono = PiloteService.GenerarPoligonoRectangular(2.5, 2.5)
        }
        Dim nombrePilote = TiposPilote.FirstOrDefault()?.Nombre
        If nombrePilote IsNot Nothing Then
            t.Pilotes = PiloteService.GenerarLayoutRectangular(2, 2, 1.8, nombrePilote)
        End If
        Modelo.TiposDado.Add(t)
        Dim vm As New TipoDadoVM(t)
        TiposDado.Add(vm)
        TipoDadoSeleccionado = vm
        OnPropertyChanged(NameOf(NumTiposDado))
        RefrescarOpcionesCimentacion()
    End Sub

    Private Sub BorrarTipoDado()
        If TipoDadoSeleccionado Is Nothing Then Return
        Modelo.TiposDado.Remove(TipoDadoSeleccionado.Modelo)
        TiposDado.Remove(TipoDadoSeleccionado)
        TipoDadoSeleccionado = TiposDado.FirstOrDefault()
        OnPropertyChanged(NameOf(NumTiposDado))
        RefrescarOpcionesCimentacion()
        RecalcularYRefrescar()
    End Sub

    Private Sub AplicarGeneradorRectangular()
        If TipoDadoSeleccionado Is Nothing Then Return
        Dim nombrePilote = TiposPilote.FirstOrDefault()?.Nombre
        If nombrePilote Is Nothing Then Return
        TipoDadoSeleccionado.ReemplazarGeometria(
            PiloteService.GenerarPoligonoRectangular(3.0, 3.0),
            PiloteService.GenerarLayoutRectangular(3, 3, 1.0, nombrePilote))
        OnPropertyChanged(NameOf(ErroresValidacion))
        OnPropertyChanged(NameOf(DadoEsValido))
    End Sub

    Private Sub AplicarGeneradorCircular()
        If TipoDadoSeleccionado Is Nothing Then Return
        Dim nombrePilote = TiposPilote.FirstOrDefault()?.Nombre
        If nombrePilote Is Nothing Then Return
        TipoDadoSeleccionado.ReemplazarGeometria(
            PiloteService.GenerarPoligonoRegular(32, 1.6),
            PiloteService.GenerarLayoutCircular(6, 1.0, nombrePilote))
        OnPropertyChanged(NameOf(ErroresValidacion))
        OnPropertyChanged(NameOf(DadoEsValido))
    End Sub

    Private Sub AplicarGeneradorPentagonal()
        If TipoDadoSeleccionado Is Nothing Then Return
        Dim nombrePilote = TiposPilote.FirstOrDefault()?.Nombre
        If nombrePilote Is Nothing Then Return
        TipoDadoSeleccionado.ReemplazarGeometria(
            PiloteService.GenerarPoligonoRegular(5, 1.75),
            PiloteService.GenerarLayoutCircular(5, 1.0, nombrePilote))
        OnPropertyChanged(NameOf(ErroresValidacion))
        OnPropertyChanged(NameOf(DadoEsValido))
    End Sub

    Private Sub AplicarGeneradorHexagonal()
        If TipoDadoSeleccionado Is Nothing Then Return
        Dim nombrePilote = TiposPilote.FirstOrDefault()?.Nombre
        If nombrePilote Is Nothing Then Return
        Dim pilotes = PiloteService.GenerarLayoutCircular(6, 1.0, nombrePilote)
        pilotes.Insert(0, New PilotePosicion(0, 0, nombrePilote))
        TipoDadoSeleccionado.ReemplazarGeometria(
            PiloteService.GenerarPoligonoRegular(6, 1.75), pilotes)
        OnPropertyChanged(NameOf(ErroresValidacion))
        OnPropertyChanged(NameOf(DadoEsValido))
    End Sub

    ''' <summary>
    ''' Puente público para que el code-behind del Window pueda re-notificar
    ''' propiedades derivadas (p.ej. ErroresValidacion) tras mutar colecciones.
    ''' </summary>
    Public Sub OnPropertyChangedProxy(propertyName As String)
        OnPropertyChanged(propertyName)
        If propertyName = NameOf(ErroresValidacion) Then
            OnPropertyChanged(NameOf(DadoEsValido))
        End If
    End Sub

    ' ── Utilidades ───────────────────────────────────────────────

    Private Sub RecargarDesdeModelo()
        TiposPilote.Clear()
        For Each t In Modelo.TiposPilote
            TiposPilote.Add(New TipoPiloteVM(t, Me))
        Next
        TiposDado.Clear()
        For Each t In Modelo.TiposDado
            TiposDado.Add(New TipoDadoVM(t))
        Next

        ' Pre-seleccionar el primer elemento para que al abrir un proyecto
        ' con pilotes guardados el panel de edición tenga DataContext. Sin
        ' esto los TextBox a la derecha quedan sin binding y parecen
        ' bloqueados — el usuario tiene que acordarse de hacer clic en la
        ' lista, cosa no obvia cuando el panel ya muestra labels.
        If TiposPilote.Count > 0 AndAlso TipoPiloteSeleccionado Is Nothing Then
            TipoPiloteSeleccionado = TiposPilote.First()
        End If
        If TiposDado.Count > 0 AndAlso TipoDadoSeleccionado Is Nothing Then
            TipoDadoSeleccionado = TiposDado.First()
        End If

        RefrescarDadosVM()
    End Sub

    Private Sub SembrarDefaults()
        ' Precarga un catálogo típico para que al abrir por primera vez el
        ' módulo haya algo con lo que jugar sin pelearse con formularios vacíos.
        Dim pp As New TipoPilote With {
            .Nombre = "PP60",
            .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6, .Longitud = 15,
            .Qc_Admisible = 1500, .Qt_Admisible = 0, .RefuerzoPorDefinir = True
        }
        Dim mp As New TipoPilote With {
            .Nombre = "MP200",
            .Tipo = eTipoPilote.Micropilote,
            .Diametro = 0.2, .Longitud = 20,
            .Qc_Admisible = 400, .Qt_Admisible = 300, .RefuerzoPorDefinir = True
        }
        Modelo.TiposPilote.Add(pp)
        Modelo.TiposPilote.Add(mp)
        TiposPilote.Add(New TipoPiloteVM(pp, Me))
        TiposPilote.Add(New TipoPiloteVM(mp, Me))

        Dim d As New TipoDado With {
            .Nombre = "D1",
            .Descripcion = "Dado típico 2x2 PP60",
            .Espesor = 0.9,
            .Recubrimiento = 0.075,
            .Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6),
            .Pilotes = PiloteService.GenerarLayoutRectangular(2, 2, 1.8, pp.Nombre)
        }
        Modelo.TiposDado.Add(d)
        TiposDado.Add(New TipoDadoVM(d))

        TipoPiloteSeleccionado = TiposPilote.First()
        TipoDadoSeleccionado = TiposDado.First()
        OnPropertyChanged(NameOf(NumTiposPilote))
        OnPropertyChanged(NameOf(NumTiposDado))
        RefrescarOpcionesCimentacion()
    End Sub

    Private Function NombreUnico(prefijo As String, existentes As IEnumerable(Of String)) As String
        Dim set1 = New HashSet(Of String)(existentes)
        Dim i = 1
        Do
            Dim candidato = $"{prefijo}{i}"
            If Not set1.Contains(candidato) Then Return candidato
            i += 1
        Loop
    End Function

End Class
