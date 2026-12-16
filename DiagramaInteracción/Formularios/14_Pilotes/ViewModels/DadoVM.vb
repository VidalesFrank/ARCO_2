''' <summary>
''' Wrapper observable de un Dado para la tabla de asignación. Tiene un
''' puntero al PiloteOverviewVM padre para resolver nombres de TipoDado al
''' bindear el ComboBox de la columna "Tipo de dado".
''' </summary>
Public Class DadoVM
    Inherits ObservableVM

    Public ReadOnly Modelo As Dado
    Private ReadOnly _parent As PiloteOverviewVM

    Public Sub New(modelo As Dado, parent As PiloteOverviewVM)
        Me.Modelo = modelo
        Me._parent = parent
    End Sub

    ''' <summary>Etiqueta del apoyo; en un dado combinado "J1 + J2 + …".</summary>
    Public ReadOnly Property JointLabel As String
        Get
            Return Modelo.EtiquetaApoyos()
        End Get
    End Property

    ''' <summary>True si varios apoyos comparten este dado.</summary>
    Public ReadOnly Property EsCombinado As Boolean
        Get
            Return Modelo.EsCombinado()
        End Get
    End Property

    Public ReadOnly Property CD_Flexion_Combinado As Double
        Get
            Return Modelo.CD_Flexion_Combinado
        End Get
    End Property

    Public ReadOnly Property CD_Cortante_Combinado As Double
        Get
            Return Modelo.CD_Cortante_Combinado
        End Get
    End Property

    ''' <summary>C/D de flexión por sección en X (dado de un apoyo). 0 = no aplica.</summary>
    Public ReadOnly Property CD_Flexion_X As Double
        Get
            Return Modelo.CD_Flexion_X
        End Get
    End Property

    ''' <summary>C/D de flexión por sección en Y. 0 = no aplica.</summary>
    Public ReadOnly Property CD_Flexion_Y As Double
        Get
            Return Modelo.CD_Flexion_Y
        End Get
    End Property

    ''' <summary>C/D de cortante 1 dir en X (a d de la cara de columna). 0 = no aplica.</summary>
    Public ReadOnly Property CD_Cortante_X As Double
        Get
            Return Modelo.CD_Cortante_X
        End Get
    End Property

    ''' <summary>C/D de cortante 1 dir en Y. 0 = no aplica.</summary>
    Public ReadOnly Property CD_Cortante_Y As Double
        Get
            Return Modelo.CD_Cortante_Y
        End Get
    End Property

    ''' <summary>C/D mínimo de punzonamiento por pilote individual (C.15.5.4). 0 = no aplica.</summary>
    Public ReadOnly Property CD_Punz_Pilote As Double
        Get
            Return Modelo.CD_Punz_Pilote
        End Get
    End Property

    ''' <summary>Número del pilote crítico de punzonamiento ("P3", vacío si no aplica).</summary>
    Public ReadOnly Property Pilote_Critico_Punz As String
        Get
            Return If(Modelo.Pilote_Critico_Punz > 0, $"P{Modelo.Pilote_Critico_Punz}", "")
        End Get
    End Property

    ''' <summary>True si el dado tiene un solo apoyo: habilita las tarjetas por sección X/Y.</summary>
    Public ReadOnly Property EsUniapoyo As Boolean
        Get
            Return Not Modelo.EsCombinado()
        End Get
    End Property

    Public ReadOnly Property SourceType As String
        Get
            Return If(String.IsNullOrEmpty(Modelo.SourceType), "—", Modelo.SourceType)
        End Get
    End Property

    ''' <summary>Verdadero si el apoyo viene de un Frame (columna).</summary>
    Public ReadOnly Property EsFrame As Boolean
        Get
            Return Modelo.SourceType IsNot Nothing AndAlso
                   Modelo.SourceType.Equals("Frame", StringComparison.OrdinalIgnoreCase)
        End Get
    End Property

    ''' <summary>Verdadero si el apoyo viene de un Pier (muro).</summary>
    Public ReadOnly Property EsPier As Boolean
        Get
            Return Modelo.SourceType IsNot Nothing AndAlso
                   Modelo.SourceType.Equals("Pier", StringComparison.OrdinalIgnoreCase)
        End Get
    End Property

    Public ReadOnly Property XGlobal As Double
        Get
            Return Modelo.X_Global
        End Get
    End Property

    Public ReadOnly Property YGlobal As Double
        Get
            Return Modelo.Y_Global
        End Get
    End Property

    Public ReadOnly Property ZBase As Double
        Get
            Return Modelo.Z_Base
        End Get
    End Property

    Public ReadOnly Property NumCombinaciones As Integer
        Get
            Return If(Modelo.Combinaciones Is Nothing, 0, Modelo.Combinaciones.Count)
        End Get
    End Property

    ''' <summary>
    ''' Combinaciones crudas tal como vinieron de ETABS (Joint Reactions o
    ''' Pier Forces invertido). Es la entrada que luego alimenta el análisis.
    ''' Se expone para que la UI pueda mostrar la trazabilidad al usuario.
    ''' </summary>
    Public ReadOnly Property Combinaciones As IEnumerable(Of CombinacionConContexto)
        Get
            If Modelo.Combinaciones Is Nothing Then
                Return Enumerable.Empty(Of CombinacionConContexto)()
            End If
            Dim seleccion As HashSet(Of String) = Nothing
            If _parent IsNot Nothing AndAlso
               _parent.Modelo IsNot Nothing AndAlso
               _parent.Modelo.ListA_Combinaciones_Design IsNot Nothing AndAlso
               _parent.Modelo.ListA_Combinaciones_Design.Count > 0 Then
                seleccion = New HashSet(Of String)(_parent.Modelo.ListA_Combinaciones_Design,
                                                   StringComparer.OrdinalIgnoreCase)
            End If
            Return Modelo.Combinaciones.Select(Function(c) New CombinacionConContexto With {
                .LoadCase = c.LoadCase,
                .FZ = c.FZ,
                .VX = c.VX,
                .VY = c.VY,
                .MX = c.MX,
                .MY = c.MY,
                .EstaEnSeleccionDiseno = (seleccion Is Nothing) OrElse seleccion.Contains(c.LoadCase)
            }).ToList()
        End Get
    End Property

    ''' <summary>Nombre del TipoDado asignado — bindeado en el ComboBox.</summary>
    Public Property NombreTipoDado As String
        Get
            Return Modelo.NombreTipoDado
        End Get
        Set(value As String)
            If Modelo.NombreTipoDado <> value Then
                Modelo.NombreTipoDado = If(value, "")
                OnPropertyChanged()
                ' Recalcular este Dado solo (opcional).
                RecalcularEste()
            End If
        End Set
    End Property

    ''' <summary>
    ''' Giro del dado en planta [°, antihorario desde X global]. Al cambiarlo
    ''' se recalcula todo (pilotes, STM y chequeos), porque los momentos de
    ''' ETABS se proyectan distinto sobre los ejes del dado.
    ''' </summary>
    Public Property AnguloPlanta As Double
        Get
            Return Modelo.AnguloPlanta
        End Get
        Set(value As Double)
            Dim v = NormalizarAngulo(value)
            If Math.Abs(Modelo.AnguloPlanta - v) > 0.000001 Then
                _parent?.RegistrarDeshacer("giro de " & Modelo.EtiquetaApoyos())
                Modelo.AnguloPlanta = v
                OnPropertyChanged()
                OnPropertyChanged(NameOf(AnguloColumnaRelativo))
                _parent?.RecalcularYRefrescar()
            End If
        End Set
    End Property

    ''' <summary>Orientación real de la columna [°]. Ver Dado.AnguloColumna.</summary>
    Public Property AnguloColumna As Double
        Get
            Return Modelo.AnguloColumna
        End Get
        Set(value As Double)
            Dim v = NormalizarAngulo(value)
            If Math.Abs(Modelo.AnguloColumna - v) > 0.000001 Then
                _parent?.RegistrarDeshacer("ángulo de la columna de " & Modelo.EtiquetaApoyos())
                Modelo.AnguloColumna = v
                OnPropertyChanged()
                OnPropertyChanged(NameOf(AnguloColumnaRelativo))
                _parent?.RecalcularYRefrescar()
            End If
        End Set
    End Property

    ''' <summary>Columna vista desde los ejes del dado [°], en (−180, 180].</summary>
    Public ReadOnly Property AnguloColumnaRelativo As Double
        Get
            Return NormalizarAngulo(Modelo.AnguloColumnaRelativo())
        End Get
    End Property

    ''' <summary>Lleva un ángulo a (−180, 180] y redondea a 0.01°.</summary>
    Public Shared Function NormalizarAngulo(a As Double) As Double
        If Double.IsNaN(a) OrElse Double.IsInfinity(a) Then Return 0
        Dim r = a Mod 360.0
        If r <= -180.0 Then r += 360.0
        If r > 180.0 Then r -= 360.0
        Return Math.Round(r, 2)
    End Function

    ''' <summary>Avisa a la UI que cambiaron los ángulos (girar/alinear desde el VM padre).</summary>
    Friend Sub NotificarAngulos()
        OnPropertyChanged(NameOf(AnguloPlanta))
        OnPropertyChanged(NameOf(AnguloColumna))
        OnPropertyChanged(NameOf(AnguloColumnaRelativo))
        OnPropertyChanged(NameOf(TextoPosicion))
    End Sub

    ''' <summary>Cómo está colocado el dado respecto a sus apoyos (columna de la tabla).</summary>
    Public ReadOnly Property TextoPosicion As String
        Get
            Select Case Modelo.ModoInsercion
                Case eInsercionDado.CentradoEnApoyos : Return "Centrado"
                Case eInsercionDado.Manual : Return $"Manual ({Modelo.CentroManual_X:0.00}; {Modelo.CentroManual_Y:0.00})"
                Case Else : Return "Según tipo"
            End Select
        End Get
    End Property

    Public Property AsignacionManual As Boolean
        Get
            Return Modelo.AsignacionManual
        End Get
        Set(value As Boolean)
            If Modelo.AsignacionManual <> value Then
                Modelo.AsignacionManual = value
                OnPropertyChanged()
            End If
        End Set
    End Property

    ''' <summary>C/D compresión del último cálculo (0 si no se ha calculado).</summary>
    Public ReadOnly Property CD_Compresion As Double
        Get
            Return Modelo.CD_Compresion
        End Get
    End Property

    Public ReadOnly Property CD_Traccion As Double
        Get
            Return Modelo.CD_Traccion
        End Get
    End Property

    ''' <summary>C/D estructural compresión del último cálculo (0 = N/A).</summary>
    Public ReadOnly Property CD_Compresion_Estructural As Double
        Get
            Return Modelo.CD_Compresion_Estructural
        End Get
    End Property

    ''' <summary>C/D estructural tracción del último cálculo (0 = N/A).</summary>
    Public ReadOnly Property CD_Traccion_Estructural As Double
        Get
            Return Modelo.CD_Traccion_Estructural
        End Get
    End Property

    ''' <summary>
    ''' Peor C/D estructural entre compresión y tracción, ignorando los
    ''' sentinelas 0 "no aplica". Se expone para mostrar como columna única
    ''' compacta en la tabla Top-10 sin romper el layout.
    ''' </summary>
    Public ReadOnly Property CD_Estructural_Minimo As Double
        Get
            Dim c = Modelo.CD_Compresion_Estructural
            Dim t = Modelo.CD_Traccion_Estructural
            If c > 0 AndAlso t > 0 Then Return Math.Min(c, t)
            If c > 0 Then Return c
            If t > 0 Then Return t
            Return 0
        End Get
    End Property

    Public ReadOnly Property Pu_Max As Double
        Get
            Return Modelo.Pu_Pilote_Max
        End Get
    End Property

    Public ReadOnly Property Pu_Min As Double
        Get
            Return Modelo.Pu_Pilote_Min
        End Get
    End Property

    Public ReadOnly Property ComboGobCompresion As String
        Get
            Return If(Modelo.Combo_Gob_Compresion, "")
        End Get
    End Property

    Private Sub RecalcularEste()
        If _parent Is Nothing Then Return
        Dim td = _parent.Modelo.BuscarTipoDado(Modelo.NombreTipoDado)
        If td Is Nothing OrElse td.Pilotes.Count = 0 Then
            Modelo.CD_Compresion = 0 : Modelo.CD_Traccion = 0
            NotificarResultados()
            Return
        End If
        Dim tp = _parent.Modelo.BuscarTipoPilote(td.Pilotes.First().NombreTipoPilote)
        If tp Is Nothing Then Return

        Dim r = PiloteService.EvaluarDado(Modelo, td, tp, _parent.Modelo)
        Modelo.Pu_Pilote_Max = r.Pu_Max_Compresion
        Modelo.Pu_Pilote_Min = r.Pu_Min_Traccion
        Modelo.CD_Compresion = r.CD_Compresion
        Modelo.CD_Traccion = r.CD_Traccion
        Modelo.Combo_Gob_Compresion = r.Combo_Gob_Compresion
        Modelo.Combo_Gob_Traccion = r.Combo_Gob_Traccion

        Dim rEstr = PiloteService.EvaluarEstructuralDado(r, td, _parent.Modelo)
        Modelo.CD_Compresion_Estructural = rEstr.CD_Compresion_Minima
        Modelo.CD_Traccion_Estructural = rEstr.CD_Traccion_Minima

        NotificarResultados()
    End Sub

    Friend Sub NotificarResultados()
        OnPropertyChanged(NameOf(CD_Compresion))
        OnPropertyChanged(NameOf(CD_Traccion))
        OnPropertyChanged(NameOf(CD_Compresion_Estructural))
        OnPropertyChanged(NameOf(CD_Traccion_Estructural))
        OnPropertyChanged(NameOf(Pu_Max))
        OnPropertyChanged(NameOf(Pu_Min))
        OnPropertyChanged(NameOf(ComboGobCompresion))
        OnPropertyChanged(NameOf(CD_Flexion_Combinado))
        OnPropertyChanged(NameOf(CD_Cortante_Combinado))
        OnPropertyChanged(NameOf(CD_Flexion_X))
        OnPropertyChanged(NameOf(CD_Flexion_Y))
        OnPropertyChanged(NameOf(CD_Cortante_X))
        OnPropertyChanged(NameOf(CD_Cortante_Y))
        OnPropertyChanged(NameOf(CD_Punz_Pilote))
        OnPropertyChanged(NameOf(Pilote_Critico_Punz))
        OnPropertyChanged(NameOf(PeorCD))
        OnPropertyChanged(NameOf(ChequeoGobernante))
        OnPropertyChanged(NameOf(ChequeosNoCumplen))
        OnPropertyChanged(NameOf(CD_Lateral))
        OnPropertyChanged(NameOf(CD_Cortante_Pilote))
        OnPropertyChanged(NameOf(Vu_Pilote_Max))
    End Sub

    ' ── Veredicto (PiloteVeredictoService: pilotes + dado) ───────

    ''' <summary>Menor C/D del apoyo entre TODOS los chequeos (0 = nada calculado).</summary>
    Public ReadOnly Property PeorCD As Double
        Get
            Return PiloteVeredictoService.PeorCD(Modelo)
        End Get
    End Property

    Public ReadOnly Property ChequeoGobernante As String
        Get
            Return PiloteVeredictoService.Gobernante(Modelo)
        End Get
    End Property

    Public ReadOnly Property ChequeosNoCumplen As String
        Get
            Return PiloteVeredictoService.TextoNoCumplen(Modelo)
        End Get
    End Property

    Public ReadOnly Property CD_Lateral As Double
        Get
            Return Modelo.CD_Lateral
        End Get
    End Property

    Public ReadOnly Property CD_Cortante_Pilote As Double
        Get
            Return Modelo.CD_Cortante_Pilote
        End Get
    End Property

    Public ReadOnly Property Vu_Pilote_Max As Double
        Get
            Return Modelo.Vu_Pilote_Max
        End Get
    End Property

End Class

''' <summary>
''' Fila para la tabla "Combinaciones del apoyo" en la vista Apoyos. Es un
''' wrapper plano de CombinacionDado + bandera de "esta combinación está en
''' la lista de diseño". Pensado solo para mostrar.
''' </summary>
Public Class CombinacionConContexto
    Public Property LoadCase As String = ""
    Public Property FZ As Double
    Public Property VX As Double
    Public Property VY As Double
    Public Property MX As Double
    Public Property MY As Double
    Public Property EstaEnSeleccionDiseno As Boolean
End Class
