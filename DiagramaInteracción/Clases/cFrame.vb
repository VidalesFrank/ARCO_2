Imports ARCO.eNumeradores
Imports System.Runtime.Serialization

<Serializable>
Public Class cFrame
    Public Property Story As String
    Public Property ElementLabel As String
    Public Property ObjectType As String
    Public Property ObjectLabel As String
    Public Property JointI As String
    Public Property JointJ As String
    Public Property Section As cSeccion
    Public Property Longitud As Double
    Public Property EstacionInicio As Double
    Public Property EstacionFinal As Double
    Public Property EnvolventeMomento As cEnvolventeMomento

    Public Property RefuerzoSuperior As New List(Of cRefuerzoTramo)
    Public Property RefuerzoInferior As New List(Of cRefuerzoTramo)
    Public Property RevisionFlexion As New List(Of cRevisionFlexionZona)

    Public Property Redistribucion As New cRedistribucionFrame
    Public Property RefuerzoTransversal As New List(Of cRefuerzoTransversalZona)
    Public Property RevisionCortante As New List(Of cRevisionCortanteZona)
    Public Property CortantePlastico As cResultadoCortantePlasticoFrame

    ''' <summary>
    ''' True si el frame es controlado por sismo. Al importar se asigna por el
    ''' heurístico (VigaService.ClasificarControlPorSismo); el usuario puede
    ''' sobreescribirlo desde la UI. Habilita los esquemas de redistribución
    ''' diagonal. Default False para proyectos .esm viejos hasta que se recalculen.
    ''' </summary>
    <OptionalField>
    Public EsControladoPorSismo As Boolean

    ''' <summary>
    ''' True cuando el usuario fijó EsControladoPorSismo desde la UI. Bloquea
    ''' el pisado por el heurístico en recálculos posteriores — una vez el
    ''' ingeniero decide, su criterio manda. Ver VigaService.CalcularEnvolventesVigas.
    ''' </summary>
    <OptionalField>
    Public ControlPorSismoManual As Boolean

    ' ── Trazabilidad del refuerzo (desde 2026-12-05, importador arco-refuerzo/1.0) ──

    ''' <summary>
    ''' True si el frame ya tiene refuerzo capturado (por la grilla manual o por el
    ''' importador JSON). Lo usan los modos "solo vacíos" y "sobrescribir sin tocar lo
    ''' editado" para preservar el trabajo del ingeniero. En .esm viejos lo decide una
    ''' heurística en OnDeserialized (ver YaTieneRefuerzoNoDefault).
    ''' </summary>
    <OptionalField>
    Public Ref_Modificado As Boolean

    ''' <summary>Rótulo del plano estructural de donde salió el refuerzo (p. ej. "V-L").
    ''' Lo pone el importador desde referencia_plano.rotulo cuando esté vacío.</summary>
    <OptionalField>
    Public NombrePlano_Rotulo As String

    ''' <summary>Calidad del emparejamiento con el plano: "exacto" / "dividido" /
    ''' "compuesto" / "por_coordenadas" / "parcial" / "ambiguo". Null = no importado.</summary>
    <OptionalField>
    Public MatchQuality As String

    ''' <summary>Confianza del dato del plano: "alta" / "media" / "baja". Null = no importado.</summary>
    <OptionalField>
    Public Confianza As String

    ' Eje estructural más cercano al apoyo (GridID de ETABS, ej. "A", "1")
    <OptionalField>
    Private _ejeApoyoI As String
    <OptionalField>
    Private _ejeApoyoJ As String

    Public Property EjeApoyo_I As String
        Get
            Return If(_ejeApoyoI, "")
        End Get
        Set(value As String)
            _ejeApoyoI = value
        End Set
    End Property

    Public Property EjeApoyo_J As String
        Get
            Return If(_ejeApoyoJ, "")
        End Get
        Set(value As String)
            _ejeApoyoJ = value
        End Set
    End Property

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        If _ejeApoyoI Is Nothing Then _ejeApoyoI = ""
        If _ejeApoyoJ Is Nothing Then _ejeApoyoJ = ""
        If RefuerzoSuperior Is Nothing Then RefuerzoSuperior = New List(Of cRefuerzoTramo)
        If RefuerzoInferior Is Nothing Then RefuerzoInferior = New List(Of cRefuerzoTramo)
        If RevisionFlexion Is Nothing Then RevisionFlexion = New List(Of cRevisionFlexionZona)
        If Redistribucion Is Nothing Then Redistribucion = New cRedistribucionFrame
        If RefuerzoTransversal Is Nothing Then RefuerzoTransversal = New List(Of cRefuerzoTransversalZona)
        If RevisionCortante Is Nothing Then RevisionCortante = New List(Of cRevisionCortanteZona)
        ' CortantePlastico puede ser Nothing en proyectos viejos — se deja null, el código lo verifica antes de usar

        ' Trazabilidad del refuerzo: en .esm guardado antes del 2026-12-05 estos campos
        ' llegan en default (False / Nothing). Para no "regalar" los frames al importador,
        ' heurística: Ref_Modificado = True si ya hay barras longitudinales o si el
        ' transversal se desvía del default automático (10 estribos / #3 / 2 ramas / 0.10 m).
        If Not Ref_Modificado Then Ref_Modificado = YaTieneRefuerzoNoDefault()
    End Sub

    ''' <summary>True si el frame tiene refuerzo capturado por encima del default: cualquier
    ''' barra longitudinal o estribos que difieran del automático de ARCO. Se usa para la
    ''' heurística de .esm viejos al deserializar.</summary>
    Public Function YaTieneRefuerzoNoDefault() As Boolean
        If RefuerzoSuperior IsNot Nothing Then
            For Each tramo In RefuerzoSuperior
                If tramo?.Barras IsNot Nothing AndAlso tramo.Barras.Values.Any(Function(c) c > 0) Then Return True
            Next
        End If
        If RefuerzoInferior IsNot Nothing Then
            For Each tramo In RefuerzoInferior
                If tramo?.Barras IsNot Nothing AndAlso tramo.Barras.Values.Any(Function(c) c > 0) Then Return True
            Next
        End If
        If RefuerzoTransversal IsNot Nothing Then
            For Each z In RefuerzoTransversal
                If z Is Nothing Then Continue For
                If z.NumEstribos <> 10 OrElse z.NumeroBarra <> 3 OrElse z.CantEstribos <> 2 _
                   OrElse Math.Abs(z.Separacion - 0.1) > 0.0001 Then Return True
            Next
        End If
        Return False
    End Function

    Public Overrides Function ToString() As String
        Return $"{Story} - {ElementLabel} - {ObjectLabel} ({JointI}, {JointJ})"
    End Function

End Class

<Serializable>
Public Class cRefuerzoTramo

    Public Property Frame As String

    Public Property Posicion As ARCO.eNumeradores.PosicionTramoViga

    Public Property Barras As New Dictionary(Of String, Integer)

End Class

<Serializable>
Public Class cRevisionFlexionZona

    Public Property Posicion As PosicionTramoViga

    ' 🔹 Datos originales (análisis)
    Public Property ResultadoBase As New cResultadoFlexion

    ' 🔹 Datos actuales (con redistribución aplicada)
    Public Property ResultadoActual As New cResultadoFlexion

    ' 🔹 Factor de redistribución
    ' En gravitacional: reduce M⁻ si Posicion = Izquierda/Derecha, o M⁺ si = Centro.
    ' En sísmica: reduce M⁻ del apoyo (se mueve diagonal a M⁺ del apoyo opuesto).
    Public Property FactorRedistribucion As Double = 0

    ' 🔹 Factor de redistribución del M⁺ en apoyo — solo sísmica, solo apoyos
    ' (Izquierda/Derecha). En Centro queda en 0; el esquema diagonal no lo usa.
    ' Default 0 preserva comportamiento para .esm viejos.
    <OptionalField>
    Public FactorRedPosApoyo As Double = 0

End Class

<Serializable>
Public Class cResultadoFlexion

    Public Property MomentoPositivo As Double
    Public Property MomentoNegativo As Double

    Public Property AsReqSup As Double
    Public Property AsReqInf As Double

    Public Property AsProvSup As Double
    Public Property AsProvInf As Double

    Public Property RatioSup As Double
    Public Property RatioInf As Double

    Public Property CumpleSuperior As Boolean
    Public Property CumpleInferior As Boolean

    ' Cuantía requerida vs cuantía máxima (NSR-10 C.10.3.5 — sección
    ' controlada por tracción con εt ≥ 0.005). True = sección sobrerreforzada
    ' y las dimensiones o fc deben aumentarse.
    <OptionalField> Public SobreRhoMaxSup As Boolean
    <OptionalField> Public SobreRhoMaxInf As Boolean

    ' Cuantía requerida absoluta ρ = As / (b·d), sin recorte por rho_temp / rho_design.
    ' Se guarda para mostrarla en tooltip y comparar contra los umbrales.
    <OptionalField> Public RhoReqSup As Double
    <OptionalField> Public RhoReqInf As Double

    ' ρ > 0.025 — cuantía excesiva por NSR-10 C.21.5.2.1 (pórticos DES/DMO).
    ' Ductilidad y confinamiento comprometidos aunque εt ≥ 0.005.
    <OptionalField> Public RhoExcesivoSup As Boolean
    <OptionalField> Public RhoExcesivoInf As Boolean

End Class

<Serializable>
Public Class cRedistribucionFrame

    ' 🔴 reducción en apoyo izquierdo
    Public Property RedNegIzq As Double = 0

    ' 🔴 reducción en apoyo derecho
    Public Property RedNegDer As Double = 0

    ' 🔵 reducción en centro
    Public Property RedPosCentro As Double = 0

End Class

<Serializable>
Public Class cSeccion

    Public Property Nombre As String

    Public Property LabelSec As String

    ' Geometría
    Public Property b As Double
    Public Property h As Double
    Public Property recubrimiento As Double

    ' Materiales
    Public Property nameMaterial As String
    Public Property fc As Double
    Public Property E As Double
    Public Property G As Double
    Public Property fy As Double

    Public ReadOnly Property d As Double
        Get
            Return h - recubrimiento
        End Get
    End Property

End Class

<Serializable>
Public Class cRefuerzoTransversalZona
    Public Property Posicion As ARCO.eNumeradores.PosicionTramoViga
    Public Property NumEstribos As Integer = 10
    Public Property NumeroBarra As Integer = 3
    Public Property CantEstribos As Integer = 2
    Public Property Separacion As Double = 0.1
End Class

<Serializable>
Public Class cRevisionCortanteZona
    Public Property Posicion As ARCO.eNumeradores.PosicionTramoViga
    Public Property Vu As Double
    Public Property Vc As Double
    Public Property Vs As Double
    Public Property phiVn As Double
    Public Property Factor As Double
    Public Property Cumple As Boolean
End Class

' ── CORTANTE PLÁSTICO (diseño por capacidad, NSR-10 C.21.5.4) ────────────────

<Serializable>
Public Class cResultadoCortantePlasticoFrame
    ' Luz libre entre caras de apoyos (m)
    Public Property Ln As Double
    ' Factor fy aplicado: 1.0 (DMO) o 1.25 (DES)
    Public Property fy_factor As Double
    ' Momentos nominales en apoyos (kN·m), φ = 1.0
    Public Property Mn_neg_izq As Double   ' As_sup izquierda
    Public Property Mn_pos_izq As Double   ' As_inf izquierda
    Public Property Mn_neg_der As Double   ' As_sup derecha
    Public Property Mn_pos_der As Double   ' As_inf derecha
    ' Cortante plástico por caso de volteo (kN)
    Public Property Ve_A As Double   ' (Mn_neg_izq + Mn_pos_der) / Ln  → volteo derecho
    Public Property Ve_B As Double   ' (Mn_pos_izq + Mn_neg_der) / Ln  → volteo izquierdo
    ' Resultados por zona confinada
    Public Property ZonaIzq As New cRevisionCortantePlasticoZona
    Public Property ZonaDer As New cRevisionCortantePlasticoZona

    ' Campo y no propiedad: el atributo OptionalField solo admite campos.
    ' Queda Nothing al abrir un .esm anterior; se recalcula al revisar la viga.
    ''' <summary>
    ''' Zona central. Ve es CONSTANTE a lo largo del vano — nace de los momentos
    ''' plasticos de los extremos — mientras que la componente gravitacional se
    ''' anula hacia el centro. Ahí los estribos van más separados, así que el
    ''' chequeo por capacidad también puede gobernar en el centro.
    ''' Queda Nothing en proyectos guardados antes de esta versión y en vanos
    ''' donde las zonas confinadas se solapan (no hay zona central).
    ''' </summary>
    <OptionalField> Public ZonaCentro As cRevisionCortantePlasticoZona

End Class

<Serializable>
Public Class cRevisionCortantePlasticoZona
    Public Property Posicion As ARCO.eNumeradores.PosicionTramoViga
    ' Cortante gravitacional en sección crítica (con signo ETABS, kN)
    Public Property Vg As Double
    ' Cortante de diseño por cada caso de volteo (kN)
    Public Property Vu_A As Double     ' Ve_A + Vg  (volteo que maximiza esta zona)
    Public Property Vu_B As Double     ' -Ve_B + Vg (volteo opuesto)
    ' Demanda de diseño = max(|Vu_A|, |Vu_B|)
    Public Property Vu_diseno As Double
    ' Capacidad (mismos estribos del chequeo estándar)
    Public Property Vc As Double
    Public Property Vs As Double
    Public Property phiVn As Double
    Public Property Factor As Double
    Public Property Cumple As Boolean
End Class