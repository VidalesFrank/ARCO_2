Imports System.Runtime.Serialization

' ═════════════════════════════════════════════════════════════════════════
'  DTOs del JSON "arco-refuerzo/1.0" (plano de refuerzo existente por objeto
'  de ETABS: Story|Label). Un archivo por estructura. Decorados con
'  <DataContract> + <DataMember(Name:="...")> para preservar las claves
'  snake_case del plugin con DataContractJsonSerializer del GAC (misma
'  decisión que ParametrosSismicosImport, commit 9e02f4a: el facade net462
'  de System.Text.Json no se ve en el pre-pass WPF).
'
'  Reglas clave:
'   - Dato desconocido = null (nunca 0): por eso los numéricos son Double?
'     o Integer?.
'   - "barras" es diccionario {"#N": cantidad}: se lee con
'     UseSimpleDictionaryFormat = True (ver RefuerzoImportService.Leer).
'   - DataContractJsonSerializer no entiende fechas ISO: las campos de fecha
'     van como String y se parsean a mano con InvariantCulture.
' ═════════════════════════════════════════════════════════════════════════

' NOTA: El DTO del root solo incluye los campos que el importador USA. DCJ ignora
' silenciosamente las claves JSON no declaradas (fuente, diametros_mm, convenciones,
' resumen, generado_por), siempre que los tipos de las declaradas coincidan.
<DataContract>
Public NotInheritable Class RefuerzoImportRootDTO
    <DataMember(Name:="esquema")> Public Property Esquema As String
    <DataMember(Name:="proyecto")> Public Property Proyecto As String
    <DataMember(Name:="almacen")> Public Property Almacen As String
    <DataMember(Name:="estructura")> Public Property Estructura As String
    <DataMember(Name:="modelo_origen")> Public Property ModeloOrigen As RefuerzoModeloOrigenDTO
    <DataMember(Name:="fecha")> Public Property Fecha As String
    <DataMember(Name:="unidades")> Public Property Unidades As RefuerzoUnidadesDTO
    <DataMember(Name:="vigas")> Public Property Vigas As List(Of RefuerzoVigaDTO)
    <DataMember(Name:="columnas")> Public Property Columnas As List(Of RefuerzoColumnaDTO)
End Class

<DataContract>
Public NotInheritable Class RefuerzoModeloOrigenDTO
    <DataMember(Name:="etabs")> Public Property Etabs As String
    <DataMember(Name:="texto_et")> Public Property TextoEt As String
    <DataMember(Name:="excel_arco")> Public Property ExcelARCO As List(Of String)
    <DataMember(Name:="pisos")> Public Property Pisos As List(Of RefuerzoPisoDTO)
End Class

<DataContract>
Public NotInheritable Class RefuerzoPisoDTO
    <DataMember(Name:="story")> Public Property Story As String
    <DataMember(Name:="nivel_m")> Public Property NivelM As Double?
End Class

<DataContract>
Public NotInheritable Class RefuerzoUnidadesDTO
    <DataMember(Name:="longitud")> Public Property Longitud As String
    <DataMember(Name:="diametro_barra")> Public Property DiametroBarra As String
    <DataMember(Name:="separacion")> Public Property Separacion As String
    <DataMember(Name:="designacion_barra")> Public Property DesignacionBarra As String
End Class

' ── Viga ──────────────────────────────────────────────────────────────────

<DataContract>
Public NotInheritable Class RefuerzoVigaDTO
    <DataMember(Name:="story")> Public Property Story As String
    <DataMember(Name:="label")> Public Property Label As String
    <DataMember(Name:="clave")> Public Property Clave As String
    <DataMember(Name:="seccion_modelo")> Public Property SeccionModelo As String
    <DataMember(Name:="longitud_m")> Public Property LongitudM As Double?
    <DataMember(Name:="eje_paralelo")> Public Property EjeParalelo As String
    <DataMember(Name:="eje_apoyo_i")> Public Property EjeApoyoI As String
    <DataMember(Name:="eje_apoyo_j")> Public Property EjeApoyoJ As String
    <DataMember(Name:="i_en_eje_ini")> Public Property IEnEjeIni As Boolean?
    <DataMember(Name:="seccion_plano")> Public Property SeccionPlano As RefuerzoSeccionPlanoDTO
    <DataMember(Name:="recubrimiento_m")> Public Property RecubrimientoM As Double?
    <DataMember(Name:="zonas")> Public Property Zonas As RefuerzoZonasDTO
    <DataMember(Name:="zona_origen_plano")> Public Property ZonaOrigenPlano As Dictionary(Of String, String)
    <DataMember(Name:="match_quality")> Public Property MatchQuality As String
    <DataMember(Name:="confianza")> Public Property Confianza As String
    <DataMember(Name:="banderas")> Public Property Banderas As List(Of String)
    <DataMember(Name:="notas")> Public Property Notas As List(Of String)
    <DataMember(Name:="referencia_plano")> Public Property ReferenciaPlano As RefuerzoReferenciaPlanoVigaDTO
End Class

<DataContract>
Public NotInheritable Class RefuerzoSeccionPlanoDTO
    <DataMember(Name:="b_m")> Public Property BM As Double?
    <DataMember(Name:="h_m")> Public Property HM As Double?
End Class

<DataContract>
Public NotInheritable Class RefuerzoZonasDTO
    <DataMember(Name:="izq")> Public Property Izq As RefuerzoZonaDTO
    <DataMember(Name:="centro")> Public Property Centro As RefuerzoZonaDTO
    <DataMember(Name:="der")> Public Property Der As RefuerzoZonaDTO
End Class

<DataContract>
Public NotInheritable Class RefuerzoZonaDTO
    <DataMember(Name:="superior")> Public Property Superior As Dictionary(Of String, Integer)
    <DataMember(Name:="inferior")> Public Property Inferior As Dictionary(Of String, Integer)
    <DataMember(Name:="estribos")> Public Property Estribos As RefuerzoEstribosVigaDTO
End Class

<DataContract>
Public NotInheritable Class RefuerzoEstribosVigaDTO
    <DataMember(Name:="num_estribos")> Public Property NumEstribos As Integer?
    <DataMember(Name:="barra")> Public Property Barra As String
    <DataMember(Name:="ramas")> Public Property Ramas As Integer?
    <DataMember(Name:="separacion_m")> Public Property SeparacionM As Double?
    <DataMember(Name:="longitud_zona_m")> Public Property LongitudZonaM As Double?
    <DataMember(Name:="texto_plano")> Public Property TextoPlano As String
    <DataMember(Name:="nota")> Public Property Nota As String
End Class

<DataContract>
Public NotInheritable Class RefuerzoReferenciaPlanoVigaDTO
    <DataMember(Name:="plano")> Public Property Plano As String
    <DataMember(Name:="rotulo")> Public Property Rotulo As String
    <DataMember(Name:="eje")> Public Property Eje As String
    <DataMember(Name:="vano")> Public Property Vano As RefuerzoVanoDTO
    <DataMember(Name:="nivel_m")> Public Property NivelM As Double?
    <DataMember(Name:="luz_ejes_m")> Public Property LuzEjesM As Double?
    <DataMember(Name:="luz_libre_m")> Public Property LuzLibreM As Double?
    <DataMember(Name:="frame_en_vano")> Public Property FrameEnVano As String
    <DataMember(Name:="origen")> Public Property Origen As String
    <DataMember(Name:="reformas")> Public Property Reformas As List(Of String)
    <DataMember(Name:="comparte_despiece_con")> Public Property ComparteDespieceCon As List(Of String)
    <DataMember(Name:="nota")> Public Property Nota As String
End Class

<DataContract>
Public NotInheritable Class RefuerzoVanoDTO
    <DataMember(Name:="eje_ini")> Public Property EjeIni As String
    <DataMember(Name:="eje_fin")> Public Property EjeFin As String
End Class

' ── Columna ───────────────────────────────────────────────────────────────

<DataContract>
Public NotInheritable Class RefuerzoColumnaDTO
    <DataMember(Name:="story")> Public Property Story As String
    <DataMember(Name:="label")> Public Property Label As String
    <DataMember(Name:="clave")> Public Property Clave As String
    <DataMember(Name:="eje")> Public Property Eje As String
    <DataMember(Name:="cota_inf_m")> Public Property CotaInfM As Double?
    <DataMember(Name:="cota_sup_m")> Public Property CotaSupM As Double?
    <DataMember(Name:="seccion_modelo")> Public Property SeccionModelo As String
    <DataMember(Name:="seccion_plano")> Public Property SeccionPlano As RefuerzoSeccionPlanoDTO
    <DataMember(Name:="top")> Public Property Top As RefuerzoExtremoColumnaDTO
    <DataMember(Name:="bottom")> Public Property Bottom As RefuerzoExtremoColumnaDTO
    <DataMember(Name:="estribos")> Public Property Estribos As RefuerzoEstribosColumnaDTO
    <DataMember(Name:="arreglo")> Public Property Arreglo As String
    <DataMember(Name:="match_quality")> Public Property MatchQuality As String
    <DataMember(Name:="confianza")> Public Property Confianza As String
    <DataMember(Name:="banderas")> Public Property Banderas As List(Of String)
    <DataMember(Name:="notas")> Public Property Notas As List(Of String)
    <DataMember(Name:="referencia_plano")> Public Property ReferenciaPlano As RefuerzoReferenciaPlanoColumnaDTO
End Class

<DataContract>
Public NotInheritable Class RefuerzoExtremoColumnaDTO
    <DataMember(Name:="barras")> Public Property Barras As Dictionary(Of String, Integer)
    <DataMember(Name:="tramo_plano")> Public Property TramoPlano As RefuerzoTramoPlanoColumnaDTO
    <DataMember(Name:="confianza")> Public Property Confianza As String
End Class

<DataContract>
Public NotInheritable Class RefuerzoTramoPlanoColumnaDTO
    <DataMember(Name:="nivel_inf_m")> Public Property NivelInfM As Double?
    <DataMember(Name:="nivel_sup_m")> Public Property NivelSupM As Double?
End Class

<DataContract>
Public NotInheritable Class RefuerzoEstribosColumnaDTO
    <DataMember(Name:="barra")> Public Property Barra As String
    <DataMember(Name:="ramas_b")> Public Property RamasB As Integer?
    <DataMember(Name:="ramas_h")> Public Property RamasH As Integer?
    <DataMember(Name:="ramas_largo")> Public Property RamasLargo As Integer?
    <DataMember(Name:="ramas_corto")> Public Property RamasCorto As Integer?
    <DataMember(Name:="sep_zona_confinada_m")> Public Property SepZonaConfinadaM As Double?
    <DataMember(Name:="sep_zona_no_confinada_m")> Public Property SepZonaNoConfinadaM As Double?
    <DataMember(Name:="num_estribos_zc")> Public Property NumEstribosZC As Integer?
    <DataMember(Name:="longitud_zona_confinada_m")> Public Property LongitudZonaConfinadaM As Double?
End Class

<DataContract>
Public NotInheritable Class RefuerzoReferenciaPlanoColumnaDTO
    <DataMember(Name:="plano")> Public Property Plano As String
    <DataMember(Name:="columna")> Public Property Columna As String
    <DataMember(Name:="tipo_plano")> Public Property TipoPlano As String
    <DataMember(Name:="origen")> Public Property Origen As String
    <DataMember(Name:="nota")> Public Property Nota As String
End Class
