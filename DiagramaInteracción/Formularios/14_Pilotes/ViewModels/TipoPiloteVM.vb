''' <summary>
''' Wrapper observable sobre TipoPilote para edición en el catálogo.
''' Modifica el modelo in-place, de modo que el .esm existente lo persiste.
''' </summary>
Public Class TipoPiloteVM
    Inherits ObservableVM

    Public ReadOnly Modelo As TipoPilote
    Private ReadOnly _parent As PiloteOverviewVM

    Public Sub New(modelo As TipoPilote, Optional parent As PiloteOverviewVM = Nothing)
        Me.Modelo = modelo
        Me._parent = parent
    End Sub

    ''' <summary>Todo dato del tipo entra al cálculo: se recalculan los apoyos.</summary>
    Private Sub Cambio()
        OnPropertyChanged(NameOf(Descripcion))
        OnPropertyChanged(NameOf(ResumenRefuerzo))
        _parent?.RecalcularYRefrescar()
    End Sub

    Public Property Nombre As String
        Get
            Return Modelo.Nombre
        End Get
        Set(value As String)
            If Modelo.Nombre <> value Then
                Dim previo = Modelo.Nombre
                Modelo.Nombre = If(value, "")
                ' Los dados y apoyos lo referencian por nombre.
                _parent?.RenombrarTipoPilote(previo, Modelo.Nombre)
                OnPropertyChanged()
                OnPropertyChanged(NameOf(Descripcion))
            End If
        End Set
    End Property

    Public Property Tipo As eTipoPilote
        Get
            Return Modelo.Tipo
        End Get
        Set(value As eTipoPilote)
            If Modelo.Tipo <> value Then
                Modelo.Tipo = value
                OnPropertyChanged()
                OnPropertyChanged(NameOf(EsPila))
                OnPropertyChanged(NameOf(NoEsPila))
                OnPropertyChanged(NameOf(EsMicropilote))
                _parent?.RefrescarOpcionesCimentacion()
                Cambio()
            End If
        End Set
    End Property

    Public Property Diametro As Double
        Get
            Return Modelo.Diametro
        End Get
        Set(value As Double)
            If Modelo.Diametro <> value Then
                Modelo.Diametro = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public Property Longitud As Double
        Get
            Return Modelo.Longitud
        End Get
        Set(value As Double)
            If Modelo.Longitud <> value Then
                Modelo.Longitud = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public Property Qc_Admisible As Double
        Get
            Return Modelo.Qc_Admisible
        End Get
        Set(value As Double)
            If Modelo.Qc_Admisible <> value Then
                Modelo.Qc_Admisible = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public Property Qt_Admisible As Double
        Get
            Return Modelo.Qt_Admisible
        End Get
        Set(value As Double)
            If Modelo.Qt_Admisible <> value Then
                Modelo.Qt_Admisible = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    ''' <summary>Capacidad admisible lateral por pilote [kN]; 0 = no se chequea.</summary>
    Public Property Qlat_Admisible As Double
        Get
            Return Modelo.Qlat_Admisible
        End Get
        Set(value As Double)
            If Modelo.Qlat_Admisible <> value Then
                Modelo.Qlat_Admisible = Math.Max(0, value)
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    ' ── Materiales y refuerzo ─────────────────────────────────────

    Public Property Fc As Double
        Get
            Return Modelo.Fc
        End Get
        Set(value As Double)
            If Modelo.Fc <> value Then
                Modelo.Fc = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property Fy As Double
        Get
            Return Modelo.Fy
        End Get
        Set(value As Double)
            If Modelo.Fy <> value Then
                Modelo.Fy = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property NumBarras_Long As Integer
        Get
            Return Modelo.NumBarras_Long
        End Get
        Set(value As Integer)
            If Modelo.NumBarras_Long <> value Then
                Modelo.NumBarras_Long = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property Diametro_Barra_Long As String
        Get
            Return Modelo.Diametro_Barra_Long
        End Get
        Set(value As String)
            If value IsNot Nothing AndAlso Modelo.Diametro_Barra_Long <> value Then
                Modelo.Diametro_Barra_Long = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property Recubrimiento As Double
        Get
            Return Modelo.Recubrimiento
        End Get
        Set(value As Double)
            If Modelo.Recubrimiento <> value Then
                Modelo.Recubrimiento = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property Barra_Transversal As String
        Get
            Return Modelo.Barra_Transversal
        End Get
        Set(value As String)
            If value IsNot Nothing AndAlso Modelo.Barra_Transversal <> value Then
                Modelo.Barra_Transversal = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property Separacion_Transversal As Double
        Get
            Return Modelo.Separacion_Transversal
        End Get
        Set(value As Double)
            If Modelo.Separacion_Transversal <> value Then
                Modelo.Separacion_Transversal = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property EsEspiral As Boolean
        Get
            Return Modelo.EsEspiral
        End Get
        Set(value As Boolean)
            If Modelo.EsEspiral <> value Then
                Modelo.EsEspiral = value
                OnPropertyChanged()
                ConfirmarRefuerzo()
                Cambio()
            End If
        End Set
    End Property

    Public Property DiametroCampana As Double
        Get
            Return Modelo.DiametroCampana
        End Get
        Set(value As Double)
            If Modelo.DiametroCampana <> value Then
                Modelo.DiametroCampana = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public Property EsfAdm_Estatico As Double
        Get
            Return Modelo.EsfAdm_Estatico
        End Get
        Set(value As Double)
            If Modelo.EsfAdm_Estatico <> value Then
                Modelo.EsfAdm_Estatico = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public Property EsfAdm_Dinamico As Double
        Get
            Return Modelo.EsfAdm_Dinamico
        End Get
        Set(value As Double)
            If Modelo.EsfAdm_Dinamico <> value Then
                Modelo.EsfAdm_Dinamico = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public Property Esf_Friccion As Double
        Get
            Return Modelo.Esf_Friccion
        End Get
        Set(value As Double)
            If Modelo.Esf_Friccion <> value Then
                Modelo.Esf_Friccion = value
                OnPropertyChanged()
                Cambio()
            End If
        End Set
    End Property

    Public ReadOnly Property BarrasDisponibles As String() = {"#2", "#3", "#4", "#5", "#6", "#7", "#8", "#10"}

    ''' <summary>El ingeniero confirmó f'c, fy y barras: se hacen los chequeos estructurales.</summary>
    Public Property RefuerzoDefinido As Boolean
        Get
            Return Not Modelo.RefuerzoPorDefinir
        End Get
        Set(value As Boolean)
            If Modelo.RefuerzoPorDefinir <> value Then Return
            Modelo.RefuerzoPorDefinir = Not value
            OnPropertyChanged()
            Cambio()
        End Set
    End Property

    ''' <summary>Editar un dato del refuerzo lo da por definido.</summary>
    Private Sub ConfirmarRefuerzo()
        If Not Modelo.RefuerzoPorDefinir Then Return
        Modelo.RefuerzoPorDefinir = False
        OnPropertyChanged(NameOf(RefuerzoDefinido))
    End Sub

    ''' <summary>Cuantía y resistencias a la vista, o qué falta.</summary>
    Public ReadOnly Property ResumenRefuerzo As String
        Get
            If Modelo.RefuerzoPorDefinir Then
                Return "Refuerzo por definir: no se revisan la resistencia axial, el cortante ni la flexo-compresión, y los apoyos quedan pendientes."
            End If
            Dim r = PiloteService.EvaluarEstructuralPilote(Modelo, 0, 0)
            If r.PhiPn_kN <= 0 Then Return String.Join(" ", r.Advertencias)
            Dim t = $"Cuantía {r.CuantiaPct:0.00} % · φPn = {r.PhiPn_kN:0} kN · φTn = {r.PhiTn_kN:0} kN"
            Dim vs = PiloteService.PhiVsPilote(Modelo)
            t &= If(vs > 0, $" · φVs = {vs:0} kN", " · sin aporte del refuerzo transversal (separación 0)")
            If r.Advertencias.Count > 0 Then t &= Environment.NewLine & String.Join(" ", r.Advertencias)
            Return t
        End Get
    End Property

    Public ReadOnly Property EsPila As Boolean
        Get
            Return Modelo.EsPila()
        End Get
    End Property

    Public ReadOnly Property NoEsPila As Boolean
        Get
            Return Not Modelo.EsPila()
        End Get
    End Property

    ''' <summary>Resumen corto para listas (ej. en el combo de un pilote).</summary>
    Public ReadOnly Property Descripcion As String
        Get
            If EsPila Then Return $"{Nombre} · Pila Ø{Diametro:0.00} m"
            Return $"{Nombre} · Ø{Diametro * 1000:0}mm · Qc={Qc_Admisible:0} kN"
        End Get
    End Property

    Public ReadOnly Property EsMicropilote As Boolean
        Get
            Return Tipo = eTipoPilote.Micropilote
        End Get
    End Property

End Class
