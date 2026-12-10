Imports System.Runtime.Serialization

''' <summary>
''' Parámetros sísmicos del edificio: zonificación, suelo, sistema, R, altura y periodos
''' (elástico y agrietado por dirección). Se captura en <see cref="Form_ParametrosSismicosEdificio"/>
''' y lo leen el Reporte Inicial de Muros (índice de rigidez, redacción), el espectro de diseño
''' (Fase 3) y el export JSON para la base de datos de la empresa (Fase 4).
'''
''' Todos los campos nuevos son <OptionalField> para que los .esm guardados antes del
''' 2026-12-04 sigan abriendo (los defaults quedan en 0, y las derivadas detectan esos ceros).
''' </summary>
<Serializable>
Public Class cParametrosSismicos

    Public Property NDE As eNumeradores.eDisipasion
    Public Property ZAS As eNumeradores.eAMZ
    Public Property TSuelo As String

    Public Property Combinacion_SismoX As String
    Public Property Combinacion_SismoY As String

    ' ── Zonificación (NSR-10 A.2) ─────────────────────────────────────────
    <OptionalField> Public Aa As Single
    <OptionalField> Public Av As Single
    <OptionalField> Public Fa As Single
    <OptionalField> Public Fv As Single
    ''' <summary>Coeficiente de importancia I (A.2.5): 1.00 / 1.10 / 1.25 / 1.50.</summary>
    <OptionalField> Public CoefI As Single

    ' ── Sistema estructural: R = R₀ · φa · φp · φr (A.3) ─────────────────
    <OptionalField> Public R0 As Single
    <OptionalField> Public PhiA As Single
    <OptionalField> Public PhiP As Single
    <OptionalField> Public PhiR As Single

    ' ── Altura y periodos ────────────────────────────────────────────────
    ''' <summary>Altura total del edificio en metros (A.4.2). Por defecto se propone la del
    ''' modelo (máx Z − mín Z de los muros), el usuario la puede ajustar.</summary>
    <OptionalField> Public H As Single
    ''' <summary>A.4.2-1: Ta = Ct · H^α. Para muros estructurales 0.049/0.75; pórticos 0.047/0.90.</summary>
    <OptionalField> Public Ct As Single
    <OptionalField> Public Alpha As Single
    ''' <summary>A.4.2-2: Cu = 1.75 − 1.2·Av·Fv, en [1.2, 1.75].</summary>
    <OptionalField> Public Cu As Single

    ''' <summary>Periodo elástico analítico (modelo sin fisurar, E·Ig). Opcional.</summary>
    <OptionalField> Public T_el_X As Single
    <OptionalField> Public T_el_Y As Single
    ''' <summary>Periodo agrietado (modelo fisurado, E·Icr). Dato del edificio para el índice
    ''' de rigidez H/Tcr del Reporte Inicial.</summary>
    <OptionalField> Public T_cr_X As Single
    <OptionalField> Public T_cr_Y As Single

    ' ── Flags del Reporte Inicial ────────────────────────────────────────
    ''' <summary>Incluir en el reporte el perfil de derivas del modelo elástico (límite 1 %).</summary>
    <OptionalField> Public IncluirDerivaElastica As Boolean = True
    ''' <summary>Incluir en el reporte el perfil de derivas del modelo agrietado (límite 1/0.7 ≈ 1.43 %).</summary>
    <OptionalField> Public IncluirDerivaAgrietada As Boolean = True

    ' ── Snapshots del plugin NSR-10 para ETABS (schemaVersion 1.1) ───────
    ' Todo <OptionalField>: los .esm anteriores al 2026-12-07 quedan con esto en Nothing,
    ' y los consumidores (futuros reportes) deben chequear nulidad antes de leer.
    ''' <summary>Modo preferido de deriva seleccionado por el usuario en el plugin
    ''' (Entrepiso / CentroMasa / Verticales / Tangente). Nothing = no se exportó.</summary>
    <OptionalField> Public ModoDerivaPreferido As String
    ''' <summary>Modos disponibles en los perfiles exportados. Vacío/Nothing = no se exportaron derivas.</summary>
    <OptionalField> Public ModosDerivaDisponibles() As String
    ''' <summary>Perfiles de deriva del modelo elástico, por modo (Entrepiso/CentroMasa/Verticales/Tangente).</summary>
    <OptionalField> Public PerfilDeriva_Elastico As cPerfilDerivaSnapshot
    ''' <summary>Perfiles de deriva del modelo fisurado (modificadores C.8.6).</summary>
    <OptionalField> Public PerfilDeriva_Fisurado As cPerfilDerivaSnapshot
    ''' <summary>Resumen sísmico del modelo elástico (Vs, Vdin, peor deriva/Q por piso, Δ top).</summary>
    <OptionalField> Public Resumen_Elastico As cResumenSnapshotSismico
    ''' <summary>Resumen sísmico del modelo fisurado.</summary>
    <OptionalField> Public Resumen_Fisurado As cResumenSnapshotSismico
    ''' <summary>Tabla piso × dirección del índice de estabilidad Q (A.6.2) — modelo elástico.</summary>
    <OptionalField> Public PDelta_Elastico As cPerfilPDelta
    ''' <summary>Tabla piso × dirección del índice de estabilidad Q — modelo fisurado.</summary>
    <OptionalField> Public PDelta_Fisurado As cPerfilPDelta

    <OnDeserialized>
    Private Sub OnDeserialized(ctx As StreamingContext)
        ' .esm viejo no tiene los flags; si vienen en False (default), asumir ambos activos.
        If Not IncluirDerivaElastica AndAlso Not IncluirDerivaAgrietada Then
            IncluirDerivaElastica = True
            IncluirDerivaAgrietada = True
        End If
    End Sub

    ' ── Derivados (no se serializan) ─────────────────────────────────────
    ''' <summary>R = R₀ · φa · φp · φr. Si alguna φ es 0 (proyecto viejo) se toma 1.</summary>
    Public ReadOnly Property R As Single
        Get
            Return R0 * FactorOUno(PhiA) * FactorOUno(PhiP) * FactorOUno(PhiR)
        End Get
    End Property

    ''' <summary>Periodo aproximado Ta = Ct·H^α (A.4.2-1). 0 si faltan datos.</summary>
    Public ReadOnly Property Ta As Single
        Get
            If Ct <= 0 OrElse Alpha <= 0 OrElse H <= 0 Then Return 0
            Return CSng(Ct * Math.Pow(H, Alpha))
        End Get
    End Property

    ''' <summary>Cu·Ta (A.4.2-2). Si no se especificó Cu, se asume 1.</summary>
    Public ReadOnly Property CuTa As Single
        Get
            If Ta = 0 Then Return 0
            Return If(Cu <= 0, Ta, Cu * Ta)
        End Get
    End Property

    ''' <summary>T de diseño = min(T analítico, Cu·Ta). Usa T agrietado si lo hay, si no el elástico.</summary>
    Public Function TDiseno(dir As eNumeradores.eDireccion) As Single
        Dim tAnal = SiTieneT(dir, If(dir = eNumeradores.eDireccion.X, T_cr_X, T_cr_Y),
                                 If(dir = eNumeradores.eDireccion.X, T_el_X, T_el_Y))
        If tAnal = 0 Then Return CuTa
        If CuTa = 0 Then Return tAnal
        Return Math.Min(tAnal, CuTa)
    End Function

    Private Shared Function FactorOUno(x As Single) As Single
        Return If(x <= 0, 1.0F, x)
    End Function

    Private Shared Function SiTieneT(dir As eNumeradores.eDireccion, cr As Single, el As Single) As Single
        If cr > 0 Then Return cr
        Return el
    End Function

End Class

' ═════════════════════════════════════════════════════════════════════════
'  Clases satélite para los snapshots del plugin NSR-10 para ETABS (v1.1).
'  Son datos de entrada capturados por el plugin — ARCO no los recalcula,
'  solo los guarda en el .esm para que reportes futuros los puedan leer.
'  Todas <Serializable> (BinaryFormatter del .esm); las propiedades Nullable
'  distinguen "no se exportó" de "cero medido".
' ═════════════════════════════════════════════════════════════════════════

''' <summary>Punto del perfil de deriva en un piso para una dirección (X ó Y).
''' Elevacion/AlturaPiso/Delta son opcionales porque algunos modos del plugin
''' no los exportan (p. ej. Tangente trae MuroCriticoLabel pero no AlturaPiso).</summary>
<Serializable>
Public Class cPuntoDeriva
    Public Property Piso As String
    Public Property Elevacion As Double?
    Public Property Razon As Double?
    Public Property Delta As Double?
    Public Property AlturaPiso As Double?
    Public Property MuroCriticoLabel As String
    Public Property AplicaTangencial As Boolean?
End Class

''' <summary>Dos listas (X e Y) de <see cref="cPuntoDeriva"/> para un mismo modo.</summary>
<Serializable>
Public Class cPerfilDirXY
    Public Property X As List(Of cPuntoDeriva)
    Public Property Y As List(Of cPuntoDeriva)
End Class

''' <summary>Perfiles de deriva por modo (Entrepiso/CentroMasa/Verticales/Tangente)
''' para un snapshot (elástico o fisurado). Lo exporta el plugin cuando el modelo
''' tiene los casos de servicio corridos.</summary>
<Serializable>
Public Class cPerfilDerivaSnapshot
    Public Property CapturadoEn As Date?
    Public Property Perfiles As Dictionary(Of String, cPerfilDirXY)
End Class

''' <summary>Peor deriva (razón) en un piso — subobjeto del resumen sísmico.</summary>
<Serializable>
Public Class cMaxDerivaPiso
    Public Property Razon As Double?
    Public Property Piso As String
End Class

''' <summary>Peor índice de estabilidad Q en un piso — subobjeto del resumen sísmico.</summary>
<Serializable>
Public Class cMaxQPiso
    Public Property Q As Double?
    Public Property Piso As String
End Class

''' <summary>Resumen sísmico de un snapshot (elástico o fisurado): combos de deriva,
''' periodo modal, cortante sísmico (Vs = estático, Vdin = dinámico escalado),
''' desplazamiento del techo, y peor deriva/Q por dirección.</summary>
<Serializable>
Public Class cResumenSnapshotSismico
    Public Property CapturadoEn As Date?
    Public Property ComboDerivaX As String
    Public Property ComboDerivaY As String
    Public Property TModalX As Double?
    Public Property TModalY As Double?
    Public Property VsX_kN As Double?
    Public Property VsY_kN As Double?
    Public Property VdinX_kN As Double?
    Public Property VdinY_kN As Double?
    Public Property DesplazTopX_m As Double?
    Public Property DesplazTopY_m As Double?
    Public Property DerivaMaxX As cMaxDerivaPiso
    Public Property DerivaMaxY As cMaxDerivaPiso
    Public Property QMaxX As cMaxQPiso
    Public Property QMaxY As cMaxQPiso
End Class

''' <summary>Punto de la tabla P-Δ (NSR-10 A.6.2): peso acumulado P, cortante V,
''' desplazamiento Δ, altura del piso, Q = P·Δ/(V·h), veredicto y factor de
''' amplificación 1/(1-Q) cuando aplica.</summary>
<Serializable>
Public Class cPuntoPDelta
    Public Property Piso As String
    Public Property Elevacion As Double?
    Public Property P_kN As Double?
    Public Property V_kN As Double?
    Public Property Delta_m As Double?
    Public Property AlturaPiso_m As Double?
    Public Property Q As Double?
    ''' <summary>String crudo del plugin ("Ok" | "Amplificar" | "Rediseñar").
    ''' Se guarda como texto para que el enum <see cref="eNumeradores.eVeredictoPDelta"/>
    ''' pueda evolucionar sin perder datos de .esm viejos.</summary>
    Public Property Veredicto As String
    Public Property FactorAmplificacion As Double?

    ''' <summary>Parseo best-effort del string en el enum. Nothing si no se reconoce.</summary>
    Public Function VeredictoEnum() As eNumeradores.eVeredictoPDelta
        If String.IsNullOrWhiteSpace(Veredicto) Then Return eNumeradores.eVeredictoPDelta.Desconocido
        Dim v As eNumeradores.eVeredictoPDelta
        If [Enum].TryParse(Veredicto.Trim(), ignoreCase:=True, result:=v) Then Return v
        Return eNumeradores.eVeredictoPDelta.Desconocido
    End Function
End Class

''' <summary>Perfil P-Δ de un snapshot (elástico o fisurado): dos listas X/Y de puntos por piso.</summary>
<Serializable>
Public Class cPerfilPDelta
    Public Property CapturadoEn As Date?
    Public Property X As List(Of cPuntoPDelta)
    Public Property Y As List(Of cPuntoPDelta)
End Class
