Imports System.IO
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json
Imports System.Text
Imports ARCO.eNumeradores

''' <summary>
''' Importador de parámetros sísmicos desde el plugin NSR-10 para ETABS. Formato
''' *.nsr10.arco.json versión 1.0 (fixture en ARCO.Tests/Fixtures/edificio_demo.nsr10.arco.json).
''' Traducción directa a cParametrosSismicos (+ cInfoProyecto para tipoSuelo/grupoUso).
''' El usuario sigue pudiendo capturar a mano; el import es un atajo, no un reemplazo.
'''
''' Parser: <see cref="DataContractJsonSerializer"/> del GAC (no agrega paquetes). Decora los
''' DTOs con <Name:="…"> para preservar las claves camelCase/PascalCase del plugin. El facade
''' net462 de System.Text.Json no exponía sus tipos al compilador de VB en el pre-pass de WPF.
''' </summary>
Public NotInheritable Class ParametrosSismicosImportService

    ''' <summary>Versiones de esquema que ARCO sabe leer. v1.0 = parámetros básicos;
    ''' v1.1 agrega perfiles de deriva por modo, resúmenes elástico/fisurado y P-Δ.</summary>
    Public Shared ReadOnly VERSIONES_SOPORTADAS As String() = {"1.0", "1.1"}

    Private Sub New()
    End Sub

    ''' <summary>Lee el archivo y devuelve el DTO. Lanza InvalidOperationException si el
    ''' archivo no existe, no es JSON válido, o si schemaVersion no está en
    ''' <see cref="VERSIONES_SOPORTADAS"/>.</summary>
    Public Shared Function Leer(path As String) As ParametrosSismicosImportDTO
        If String.IsNullOrWhiteSpace(path) Then Throw New ArgumentNullException(NameOf(path))
        If Not File.Exists(path) Then Throw New FileNotFoundException("No se encontró el archivo.", path)
        Dim bytes = File.ReadAllBytes(path)
        Dim dto As ParametrosSismicosImportDTO
        Try
            Dim ajustes As New DataContractJsonSerializerSettings With {.UseSimpleDictionaryFormat = True}
            Dim ser As New DataContractJsonSerializer(GetType(ParametrosSismicosImportDTO), ajustes)
            Using ms As New MemoryStream(bytes)
                dto = CType(ser.ReadObject(ms), ParametrosSismicosImportDTO)
            End Using
        Catch ex As SerializationException
            Throw New InvalidOperationException("El archivo no es JSON válido: " & ex.Message, ex)
        End Try
        If dto Is Nothing Then Throw New InvalidOperationException("El JSON está vacío.")
        Dim v = If(dto.SchemaVersion, "")
        If Array.IndexOf(VERSIONES_SOPORTADAS, v) < 0 Then
            Throw New InvalidOperationException(
                $"Esquema no soportado (schemaVersion = '{v}', ARCO espera {String.Join(" ó ", VERSIONES_SOPORTADAS)}).")
        End If
        Return dto
    End Function

    ''' <summary>True si el DTO viene del esquema v1.1 (trae derivas por modo, resúmenes y P-Δ).</summary>
    Public Shared Function EsVersion11(dto As ParametrosSismicosImportDTO) As Boolean
        Return dto IsNot Nothing AndAlso String.Equals(dto.SchemaVersion, "1.1", StringComparison.Ordinal)
    End Function

    ''' <summary>True si cParametrosSismicos ya tiene algún valor distinto del default.
    ''' La UI usa esto para preguntar antes de sobrescribir. Incluye los snapshots v1.1.</summary>
    Public Shared Function TieneDatosPrevios(ps As cParametrosSismicos) As Boolean
        If ps Is Nothing Then Return False
        Return ps.Aa > 0 OrElse ps.Av > 0 OrElse ps.Fa > 0 OrElse ps.Fv > 0 OrElse ps.CoefI > 0 _
               OrElse ps.R0 > 0 OrElse ps.PhiA > 0 OrElse ps.PhiP > 0 OrElse ps.PhiR > 0 _
               OrElse ps.H > 0 OrElse ps.Ct > 0 OrElse ps.Alpha > 0 OrElse ps.Cu > 0 _
               OrElse ps.T_el_X > 0 OrElse ps.T_el_Y > 0 OrElse ps.T_cr_X > 0 OrElse ps.T_cr_Y > 0 _
               OrElse ps.PerfilDeriva_Elastico IsNot Nothing OrElse ps.PerfilDeriva_Fisurado IsNot Nothing _
               OrElse ps.Resumen_Elastico IsNot Nothing OrElse ps.Resumen_Fisurado IsNot Nothing _
               OrElse ps.PDelta_Elastico IsNot Nothing OrElse ps.PDelta_Fisurado IsNot Nothing
    End Function

    ''' <summary>
    ''' Vuelca el DTO en el proyecto. Cuando <paramref name="sobrescribirTodo"/> es False,
    ''' solo escribe los campos que estén en 0/vacío (preserva lo capturado a mano).
    ''' Devuelve el número de campos escritos; útil para el resumen del MessageBox.
    ''' </summary>
    Public Shared Function Aplicar(ps As cParametrosSismicos, info As cInfoProyecto,
                                    dto As ParametrosSismicosImportDTO,
                                    sobrescribirTodo As Boolean) As Integer
        If ps Is Nothing OrElse dto Is Nothing Then Return 0
        Dim n As Integer = 0

        ' ── Zonificación ─────────────────────────────────────────────────
        Dim z = dto.Zonificacion
        If z IsNot Nothing Then
            If AsignarSingle(ps.Aa, z.Aa, sobrescribirTodo) Then ps.Aa = CSng(z.Aa.Value) : n += 1
            If AsignarSingle(ps.Av, z.Av, sobrescribirTodo) Then ps.Av = CSng(z.Av.Value) : n += 1
            If AsignarSingle(ps.Fa, z.Fa, sobrescribirTodo) Then ps.Fa = CSng(z.Fa.Value) : n += 1
            If AsignarSingle(ps.Fv, z.Fv, sobrescribirTodo) Then ps.Fv = CSng(z.Fv.Value) : n += 1
            If AsignarSingle(ps.CoefI, z.CoefI, sobrescribirTodo) Then ps.CoefI = CSng(z.CoefI.Value) : n += 1
            If info IsNot Nothing Then
                If Not String.IsNullOrWhiteSpace(z.TipoSuelo) Then
                    Dim suelo As eGrupoSuelo
                    If ParseEnum(Of eGrupoSuelo)(z.TipoSuelo, suelo) Then
                        info.TipoSuelo = suelo : n += 1
                    End If
                End If
                If Not String.IsNullOrWhiteSpace(z.GrupoUso) Then
                    Dim gu As eGrupoUso
                    If ParseEnum(Of eGrupoUso)(z.GrupoUso, gu) Then
                        info.GrupoUso = gu : n += 1
                    End If
                End If
            End If
        End If

        ' ── Localización (zona amenaza → cParametrosSismicos.ZAS) ────────
        Dim loc = dto.Localizacion
        If loc IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(loc.ZonaAmenaza) Then
            Dim zas As eAMZ
            If ParseEnum(Of eAMZ)(loc.ZonaAmenaza, zas) Then
                ps.ZAS = zas : n += 1
            End If
        End If

        ' ── Sistema (NDE; descripción y R derivado no se guardan) ────────
        Dim s = dto.Sistema
        If s IsNot Nothing Then
            If Not String.IsNullOrWhiteSpace(s.NDE) Then
                Dim nde As eDisipasion
                If ParseEnum(Of eDisipasion)(s.NDE, nde) Then
                    ps.NDE = nde : n += 1
                End If
            End If
            If AsignarSingle(ps.R0, s.R0, sobrescribirTodo) Then ps.R0 = CSng(s.R0.Value) : n += 1
            If AsignarSingle(ps.PhiA, s.PhiA, sobrescribirTodo) Then ps.PhiA = CSng(s.PhiA.Value) : n += 1
            If AsignarSingle(ps.PhiP, s.PhiP, sobrescribirTodo) Then ps.PhiP = CSng(s.PhiP.Value) : n += 1
            If AsignarSingle(ps.PhiR, s.PhiR, sobrescribirTodo) Then ps.PhiR = CSng(s.PhiR.Value) : n += 1
            ' s.R es derivado; cParametrosSismicos.R es ReadOnly.
            ' Sistema estructural desde sistema.clave (claves estables del plugin).
            If info IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(s.Clave) Then
                Dim sist As eSistemaEstructural
                If TryMapearSistemaEstructural(s.Clave, sist) Then
                    If sobrescribirTodo OrElse info.SistemaEstructural = eSistemaEstructural.Porticos Then
                        ' Nota: Porticos es el valor por defecto del enum (0); si lo escribió a mano
                        ' el usuario antes, "sobrescribirTodo=False" no distingue — se respeta siempre
                        ' cuando sobrescribirTodo=True; en caso contrario, se pisa solo si queda en
                        ' el default. Es la misma regla implícita que aplica para NDE y ZAS.
                        info.SistemaEstructural = sist : n += 1
                    End If
                End If
            End If
        End If

        ' ── Altura ───────────────────────────────────────────────────────
        Dim alt = dto.Altura
        If alt IsNot Nothing Then
            If AsignarSingle(ps.H, alt.H, sobrescribirTodo) Then ps.H = CSng(alt.H.Value) : n += 1
        End If

        ' ── Periodo aproximado (Ta y CuTa son derivados, ReadOnly) ───────
        Dim pa = dto.PeriodoAproximado
        If pa IsNot Nothing Then
            If AsignarSingle(ps.Ct, pa.Ct, sobrescribirTodo) Then ps.Ct = CSng(pa.Ct.Value) : n += 1
            If AsignarSingle(ps.Alpha, pa.Alpha, sobrescribirTodo) Then ps.Alpha = CSng(pa.Alpha.Value) : n += 1
            If AsignarSingle(ps.Cu, pa.Cu, sobrescribirTodo) Then ps.Cu = CSng(pa.Cu.Value) : n += 1
        End If

        ' ── Periodos analíticos ──────────────────────────────────────────
        Dim pan = dto.PeriodosAnaliticos
        If pan IsNot Nothing Then
            If AsignarSingle(ps.T_el_X, pan.T_el_X, sobrescribirTodo) Then ps.T_el_X = CSng(pan.T_el_X.Value) : n += 1
            If AsignarSingle(ps.T_el_Y, pan.T_el_Y, sobrescribirTodo) Then ps.T_el_Y = CSng(pan.T_el_Y.Value) : n += 1
            If AsignarSingle(ps.T_cr_X, pan.T_cr_X, sobrescribirTodo) Then ps.T_cr_X = CSng(pan.T_cr_X.Value) : n += 1
            If AsignarSingle(ps.T_cr_Y, pan.T_cr_Y, sobrescribirTodo) Then ps.T_cr_Y = CSng(pan.T_cr_Y.Value) : n += 1
        End If

        ' ── Snapshots v1.1 (derivas por modo, resúmenes, P-Δ) ────────────
        ' Reemplazo completo (no se mezcla por campo): o viene el bloque y pisa,
        ' o no viene y se deja lo que había. El modo "solo llenar vacíos" aplica
        ' solo cuando el campo destino ya está en Nothing.
        If dto.Derivas IsNot Nothing Then
            If Not String.IsNullOrWhiteSpace(dto.Derivas.ModoPreferido) _
               AndAlso (sobrescribirTodo OrElse String.IsNullOrEmpty(ps.ModoDerivaPreferido)) Then
                ps.ModoDerivaPreferido = dto.Derivas.ModoPreferido : n += 1
            End If
            If dto.Derivas.ModosDisponibles IsNot Nothing AndAlso dto.Derivas.ModosDisponibles.Length > 0 _
               AndAlso (sobrescribirTodo OrElse ps.ModosDerivaDisponibles Is Nothing OrElse ps.ModosDerivaDisponibles.Length = 0) Then
                ps.ModosDerivaDisponibles = CType(dto.Derivas.ModosDisponibles.Clone(), String())
                n += 1
            End If
            If dto.Derivas.Elastico IsNot Nothing _
               AndAlso (sobrescribirTodo OrElse ps.PerfilDeriva_Elastico Is Nothing) Then
                ps.PerfilDeriva_Elastico = MapearPerfilDeriva(dto.Derivas.Elastico) : n += 1
            End If
            If dto.Derivas.Fisurado IsNot Nothing _
               AndAlso (sobrescribirTodo OrElse ps.PerfilDeriva_Fisurado Is Nothing) Then
                ps.PerfilDeriva_Fisurado = MapearPerfilDeriva(dto.Derivas.Fisurado) : n += 1
            End If
        End If

        If dto.Resumenes IsNot Nothing Then
            If dto.Resumenes.Elastico IsNot Nothing _
               AndAlso (sobrescribirTodo OrElse ps.Resumen_Elastico Is Nothing) Then
                ps.Resumen_Elastico = MapearResumen(dto.Resumenes.Elastico) : n += 1
            End If
            If dto.Resumenes.Fisurado IsNot Nothing _
               AndAlso (sobrescribirTodo OrElse ps.Resumen_Fisurado Is Nothing) Then
                ps.Resumen_Fisurado = MapearResumen(dto.Resumenes.Fisurado) : n += 1
            End If
        End If

        If dto.PDelta IsNot Nothing Then
            If dto.PDelta.Elastico IsNot Nothing _
               AndAlso (sobrescribirTodo OrElse ps.PDelta_Elastico Is Nothing) Then
                ps.PDelta_Elastico = MapearPDelta(dto.PDelta.Elastico) : n += 1
            End If
            If dto.PDelta.Fisurado IsNot Nothing _
               AndAlso (sobrescribirTodo OrElse ps.PDelta_Fisurado Is Nothing) Then
                ps.PDelta_Fisurado = MapearPDelta(dto.PDelta.Fisurado) : n += 1
            End If
        End If

        Return n
    End Function

    Private Shared Function ParseFecha(iso As String) As Date?
        If String.IsNullOrWhiteSpace(iso) Then Return Nothing
        Dim d As Date
        If DateTime.TryParse(iso, Globalization.CultureInfo.InvariantCulture,
                             Globalization.DateTimeStyles.AssumeLocal, d) Then Return d
        Return Nothing
    End Function

    Private Shared Function MapearPuntoDeriva(p As DerivaPuntoDTO) As cPuntoDeriva
        If p Is Nothing Then Return Nothing
        Return New cPuntoDeriva With {
            .Piso = p.Piso,
            .Elevacion = p.Elevacion,
            .Razon = p.Razon,
            .Delta = p.Delta,
            .AlturaPiso = p.AlturaPiso,
            .MuroCriticoLabel = p.MuroCriticoLabel,
            .AplicaTangencial = p.AplicaTangencial
        }
    End Function

    Private Shared Function MapearPuntosDeriva(arr As DerivaPuntoDTO()) As List(Of cPuntoDeriva)
        If arr Is Nothing Then Return New List(Of cPuntoDeriva)()
        Dim lista As New List(Of cPuntoDeriva)(arr.Length)
        For Each p In arr
            Dim m = MapearPuntoDeriva(p)
            If m IsNot Nothing Then lista.Add(m)
        Next
        Return lista
    End Function

    Private Shared Function MapearPerfilDeriva(dto As DerivasPerfilDTO) As cPerfilDerivaSnapshot
        If dto Is Nothing Then Return Nothing
        Dim snap As New cPerfilDerivaSnapshot With {.CapturadoEn = ParseFecha(dto.CapturadoEn),
                                                    .Perfiles = New Dictionary(Of String, cPerfilDirXY)()}
        If dto.Perfiles IsNot Nothing Then
            For Each kv In dto.Perfiles
                If kv.Value Is Nothing Then Continue For
                snap.Perfiles(kv.Key) = New cPerfilDirXY With {
                    .X = MapearPuntosDeriva(kv.Value.X),
                    .Y = MapearPuntosDeriva(kv.Value.Y)
                }
            Next
        End If
        Return snap
    End Function

    Private Shared Function MapearMaxDeriva(dto As MaxDerivaPisoDTO) As cMaxDerivaPiso
        If dto Is Nothing Then Return Nothing
        Return New cMaxDerivaPiso With {.Razon = dto.Razon, .Piso = dto.Piso}
    End Function

    Private Shared Function MapearMaxQ(dto As MaxQPisoDTO) As cMaxQPiso
        If dto Is Nothing Then Return Nothing
        Return New cMaxQPiso With {.Q = dto.Q, .Piso = dto.Piso}
    End Function

    Private Shared Function MapearResumen(dto As ResumenSismicoDTO) As cResumenSnapshotSismico
        If dto Is Nothing Then Return Nothing
        Return New cResumenSnapshotSismico With {
            .CapturadoEn = ParseFecha(dto.CapturadoEn),
            .ComboDerivaX = dto.ComboDerivaX,
            .ComboDerivaY = dto.ComboDerivaY,
            .TModalX = dto.TModalX, .TModalY = dto.TModalY,
            .VsX_kN = dto.VsX_kN, .VsY_kN = dto.VsY_kN,
            .VdinX_kN = dto.VdinX_kN, .VdinY_kN = dto.VdinY_kN,
            .DesplazTopX_m = dto.DesplazTopX_m, .DesplazTopY_m = dto.DesplazTopY_m,
            .DerivaMaxX = MapearMaxDeriva(dto.DerivaMaxX),
            .DerivaMaxY = MapearMaxDeriva(dto.DerivaMaxY),
            .QMaxX = MapearMaxQ(dto.QMaxX),
            .QMaxY = MapearMaxQ(dto.QMaxY)
        }
    End Function

    Private Shared Function MapearPuntoPDelta(dto As PuntoPDeltaDTO) As cPuntoPDelta
        If dto Is Nothing Then Return Nothing
        Return New cPuntoPDelta With {
            .Piso = dto.Piso, .Elevacion = dto.Elevacion,
            .P_kN = dto.P_kN, .V_kN = dto.V_kN,
            .Delta_m = dto.Delta_m, .AlturaPiso_m = dto.AlturaPiso_m,
            .Q = dto.Q, .Veredicto = dto.Veredicto,
            .FactorAmplificacion = dto.FactorAmplificacion
        }
    End Function

    Private Shared Function MapearPuntosPDelta(arr As PuntoPDeltaDTO()) As List(Of cPuntoPDelta)
        If arr Is Nothing Then Return New List(Of cPuntoPDelta)()
        Dim lista As New List(Of cPuntoPDelta)(arr.Length)
        For Each p In arr
            Dim m = MapearPuntoPDelta(p)
            If m IsNot Nothing Then lista.Add(m)
        Next
        Return lista
    End Function

    Private Shared Function MapearPDelta(dto As PDeltaPerfilDTO) As cPerfilPDelta
        If dto Is Nothing Then Return Nothing
        Return New cPerfilPDelta With {
            .CapturadoEn = ParseFecha(dto.CapturadoEn),
            .X = MapearPuntosPDelta(dto.X),
            .Y = MapearPuntosPDelta(dto.Y)
        }
    End Function

    ''' <summary>Resumen de origen: "Edificio.EDB (exportado 2026-12-04 15:30)" o similar
    ''' con los datos que haya en el JSON; para el MessageBox de confirmación.</summary>
    Public Shared Function DescribirOrigen(dto As ParametrosSismicosImportDTO) As String
        If dto?.Origen Is Nothing Then Return "fuente desconocida"
        Dim o = dto.Origen
        Dim partes As New List(Of String)
        If Not String.IsNullOrWhiteSpace(o.ModeloEtabs) Then partes.Add(IO.Path.GetFileName(o.ModeloEtabs))
        Dim fecha = o.FechaExportParsed
        If fecha.HasValue Then
            partes.Add("exportado " & fecha.Value.ToString("yyyy-MM-dd HH:mm", Globalization.CultureInfo.InvariantCulture))
        End If
        If partes.Count = 0 Then Return "fuente desconocida"
        If partes.Count = 1 Then Return partes(0)
        Return partes(0) & " (" & partes(1) & ")"
    End Function

    ''' <summary>True si el campo destino puede recibir el valor: existe en el JSON (no null)
    ''' y o bien se pide sobrescribir todo, o bien el campo actual está "vacío" (= 0).</summary>
    Private Shared Function AsignarSingle(valorActual As Single, valorJson As Double?, sobrescribir As Boolean) As Boolean
        If Not valorJson.HasValue Then Return False
        Return sobrescribir OrElse valorActual = 0
    End Function

    Private Shared Function ParseEnum(Of T As Structure)(valor As String, ByRef resultado As T) As Boolean
        If String.IsNullOrWhiteSpace(valor) Then Return False
        Try
            resultado = CType([Enum].Parse(GetType(T), valor.Trim(), ignoreCase:=True), T)
            Return True
        Catch
            Return False
        End Try
    End Function

    ''' <summary>Traduce las claves estables de <c>SistemasResistentes</c> del plugin
    ''' (PORTICOS_CONCRETO / MUROS_CONCRETO / COMBINADO_CONCRETO) al enum de ARCO.
    ''' Devuelve False si la clave es desconocida — el formulario puede pedirle al
    ''' usuario que lo elija a mano.</summary>
    Public Shared Function TryMapearSistemaEstructural(clave As String, ByRef resultado As eSistemaEstructural) As Boolean
        If String.IsNullOrWhiteSpace(clave) Then Return False
        Select Case clave.Trim().ToUpperInvariant()
            Case "PORTICOS_CONCRETO"
                resultado = eSistemaEstructural.Porticos : Return True
            Case "MUROS_CONCRETO"
                resultado = eSistemaEstructural.MCR : Return True
            Case "COMBINADO_CONCRETO"
                resultado = eSistemaEstructural.Combinado : Return True
            Case Else
                Return False
        End Select
    End Function

End Class

' ═════════════════════════════════════════════════════════════════════════
'  DTOs del JSON (schemaVersion 1.0 del plugin NSR-10 para ETABS).
'  <DataContract> + <DataMember(Name := "...")> para preservar las claves
'  del plugin tal cual (camelCase para la mayoría, PascalCase para Aa/Av/
'  Fa/Fv, snake con underscore para T_el_X / T_cr_X). Los numéricos son
'  Double? para distinguir "no vino" de "vino en 0".
' ═════════════════════════════════════════════════════════════════════════

<DataContract>
Public NotInheritable Class ParametrosSismicosImportDTO
    <DataMember(Name:="schemaVersion")> Public Property SchemaVersion As String
    <DataMember(Name:="origen")> Public Property Origen As OrigenDTO
    <DataMember(Name:="localizacion")> Public Property Localizacion As LocalizacionDTO
    <DataMember(Name:="zonificacion")> Public Property Zonificacion As ZonificacionDTO
    <DataMember(Name:="sistema")> Public Property Sistema As SistemaDTO
    <DataMember(Name:="altura")> Public Property Altura As AlturaDTO
    <DataMember(Name:="periodoAproximado")> Public Property PeriodoAproximado As PeriodoAproximadoDTO
    <DataMember(Name:="periodosAnaliticos")> Public Property PeriodosAnaliticos As PeriodosAnaliticosDTO
    ' ── v1.1 ────────────────────────────────────────────────────────────
    <DataMember(Name:="derivas")> Public Property Derivas As DerivasDTO
    <DataMember(Name:="resumenes")> Public Property Resumenes As ResumenesDTO
    <DataMember(Name:="pDelta")> Public Property PDelta As PDeltaDTO
End Class

<DataContract>
Public NotInheritable Class OrigenDTO
    <DataMember(Name:="plugin")> Public Property Plugin As String
    <DataMember(Name:="pluginVersion")> Public Property PluginVersion As String
    <DataMember(Name:="modeloEtabs")> Public Property ModeloEtabs As String
    ''' <summary>Fecha de export del plugin en ISO 8601 ("2026-12-04T15:30:00"). Se guarda como
    ''' String porque DataContractJsonSerializer solo lee el formato "/Date(…)/" de Microsoft.
    ''' Para obtenerla parseada usar <see cref="FechaExportParsed"/>.</summary>
    <DataMember(Name:="fechaExport")> Public Property FechaExport As String

    Public ReadOnly Property FechaExportParsed As DateTime?
        Get
            If String.IsNullOrWhiteSpace(FechaExport) Then Return Nothing
            Dim fecha As DateTime
            If DateTime.TryParse(FechaExport, Globalization.CultureInfo.InvariantCulture,
                                 Globalization.DateTimeStyles.AssumeLocal, fecha) Then Return fecha
            Return Nothing
        End Get
    End Property
End Class

' NOTA: El plugin NSR10Etabs usa System.Text.Json con JsonNamingPolicy.CamelCase,
' así que TODAS las claves salen en camelCase. Los nombres de DataMember deben
' coincidir exactamente (DCJS no hace ignoreCase en los nombres de miembros).
' La política baja el primer char de cada palabra PascalCase pero deja intactos
' los underscores: Aa→aa, R0→r0, H→h, T_el_X→t_el_X, VsX_kN→vsX_kN.

<DataContract>
Public NotInheritable Class LocalizacionDTO
    <DataMember(Name:="municipio")> Public Property Municipio As String
    ''' <summary>DANE del municipio. El plugin lo emite como entero (p. ej. 5001);
    ''' los fixtures viejos lo tenían como string ("05001"). Integer? admite ambos
    ''' escenarios sin perder el "no vino" vs "cero".</summary>
    <DataMember(Name:="codigoDane")> Public Property CodigoDane As Integer?
    <DataMember(Name:="zonaAmenaza")> Public Property ZonaAmenaza As String
End Class

<DataContract>
Public NotInheritable Class ZonificacionDTO
    <DataMember(Name:="aa")> Public Property Aa As Double?
    <DataMember(Name:="av")> Public Property Av As Double?
    <DataMember(Name:="fa")> Public Property Fa As Double?
    <DataMember(Name:="fv")> Public Property Fv As Double?
    <DataMember(Name:="tipoSuelo")> Public Property TipoSuelo As String
    <DataMember(Name:="coefI")> Public Property CoefI As Double?
    <DataMember(Name:="grupoUso")> Public Property GrupoUso As String
End Class

<DataContract>
Public NotInheritable Class SistemaDTO
    <DataMember(Name:="nde")> Public Property NDE As String
    ''' <summary>Clave NSR-10 del renglón (A.3-1b, A.3-4a, …). Sirve para inferir
    ''' <c>eSistemaEstructural</c> cuando el plugin no lo exporta explícito.</summary>
    <DataMember(Name:="clave")> Public Property Clave As String
    <DataMember(Name:="descripcion")> Public Property Descripcion As String
    <DataMember(Name:="r0")> Public Property R0 As Double?
    <DataMember(Name:="phiA")> Public Property PhiA As Double?
    <DataMember(Name:="phiP")> Public Property PhiP As Double?
    <DataMember(Name:="phiR")> Public Property PhiR As Double?
    <DataMember(Name:="r")> Public Property R As Double?
End Class

<DataContract>
Public NotInheritable Class AlturaDTO
    <DataMember(Name:="h")> Public Property H As Double?
    <DataMember(Name:="unidad")> Public Property Unidad As String
    <DataMember(Name:="fuente")> Public Property Fuente As String
End Class

<DataContract>
Public NotInheritable Class PeriodoAproximadoDTO
    <DataMember(Name:="ct")> Public Property Ct As Double?
    <DataMember(Name:="alpha")> Public Property Alpha As Double?
    <DataMember(Name:="ta")> Public Property Ta As Double?
    <DataMember(Name:="cu")> Public Property Cu As Double?
    <DataMember(Name:="cuTa")> Public Property CuTa As Double?
End Class

<DataContract>
Public NotInheritable Class PeriodosAnaliticosDTO
    <DataMember(Name:="t_el_X")> Public Property T_el_X As Double?
    <DataMember(Name:="t_el_Y")> Public Property T_el_Y As Double?
    <DataMember(Name:="t_cr_X")> Public Property T_cr_X As Double?
    <DataMember(Name:="t_cr_Y")> Public Property T_cr_Y As Double?
    <DataMember(Name:="fuenteElastico")> Public Property FuenteElastico As String
    <DataMember(Name:="fuenteAgrietado")> Public Property FuenteAgrietado As String
End Class

' ═════════════════════════════════════════════════════════════════════════
'  DTOs v1.1: derivas por modo, resúmenes elástico/fisurado y P-Δ por piso.
'  El plugin exporta las derivas crudas (razón = Δ/h sin amplificar); ARCO
'  decide aparte si las muestra o les aplica el factor de agrietamiento.
' ═════════════════════════════════════════════════════════════════════════

<DataContract>
Public NotInheritable Class DerivasDTO
    <DataMember(Name:="modoPreferido")> Public Property ModoPreferido As String
    <DataMember(Name:="modosDisponibles")> Public Property ModosDisponibles As String()
    <DataMember(Name:="unidad")> Public Property Unidad As String
    <DataMember(Name:="nota")> Public Property Nota As String
    <DataMember(Name:="elastico")> Public Property Elastico As DerivasPerfilDTO
    <DataMember(Name:="fisurado")> Public Property Fisurado As DerivasPerfilDTO
End Class

<DataContract>
Public NotInheritable Class DerivasPerfilDTO
    <DataMember(Name:="capturadoEn")> Public Property CapturadoEn As String
    ''' <summary>Diccionario modo → perfil XY. Claves esperadas: Entrepiso, CentroMasa,
    ''' Verticales, Tangente — pero cualquiera se acepta (plugin puede agregar más).</summary>
    <DataMember(Name:="perfiles")> Public Property Perfiles As Dictionary(Of String, DerivasModoXYDTO)
End Class

<DataContract>
Public NotInheritable Class DerivasModoXYDTO
    <DataMember(Name:="x")> Public Property X As DerivaPuntoDTO()
    <DataMember(Name:="y")> Public Property Y As DerivaPuntoDTO()
End Class

<DataContract>
Public NotInheritable Class DerivaPuntoDTO
    <DataMember(Name:="piso")> Public Property Piso As String
    <DataMember(Name:="elevacion")> Public Property Elevacion As Double?
    <DataMember(Name:="razon")> Public Property Razon As Double?
    <DataMember(Name:="delta")> Public Property Delta As Double?
    <DataMember(Name:="alturaPiso")> Public Property AlturaPiso As Double?
    <DataMember(Name:="muroCriticoLabel")> Public Property MuroCriticoLabel As String
    <DataMember(Name:="aplicaTangencial")> Public Property AplicaTangencial As Boolean?
End Class

<DataContract>
Public NotInheritable Class ResumenesDTO
    <DataMember(Name:="elastico")> Public Property Elastico As ResumenSismicoDTO
    <DataMember(Name:="fisurado")> Public Property Fisurado As ResumenSismicoDTO
End Class

<DataContract>
Public NotInheritable Class ResumenSismicoDTO
    <DataMember(Name:="capturadoEn")> Public Property CapturadoEn As String
    <DataMember(Name:="comboDerivaX")> Public Property ComboDerivaX As String
    <DataMember(Name:="comboDerivaY")> Public Property ComboDerivaY As String
    <DataMember(Name:="tModalX")> Public Property TModalX As Double?
    <DataMember(Name:="tModalY")> Public Property TModalY As Double?
    <DataMember(Name:="vsX_kN")> Public Property VsX_kN As Double?
    <DataMember(Name:="vsY_kN")> Public Property VsY_kN As Double?
    <DataMember(Name:="vdinX_kN")> Public Property VdinX_kN As Double?
    <DataMember(Name:="vdinY_kN")> Public Property VdinY_kN As Double?
    <DataMember(Name:="desplazTopX_m")> Public Property DesplazTopX_m As Double?
    <DataMember(Name:="desplazTopY_m")> Public Property DesplazTopY_m As Double?
    <DataMember(Name:="derivaMaxX")> Public Property DerivaMaxX As MaxDerivaPisoDTO
    <DataMember(Name:="derivaMaxY")> Public Property DerivaMaxY As MaxDerivaPisoDTO
    <DataMember(Name:="qMaxX")> Public Property QMaxX As MaxQPisoDTO
    <DataMember(Name:="qMaxY")> Public Property QMaxY As MaxQPisoDTO
End Class

<DataContract>
Public NotInheritable Class MaxDerivaPisoDTO
    <DataMember(Name:="razon")> Public Property Razon As Double?
    <DataMember(Name:="piso")> Public Property Piso As String
End Class

<DataContract>
Public NotInheritable Class MaxQPisoDTO
    <DataMember(Name:="q")> Public Property Q As Double?
    <DataMember(Name:="piso")> Public Property Piso As String
End Class

<DataContract>
Public NotInheritable Class PDeltaDTO
    <DataMember(Name:="elastico")> Public Property Elastico As PDeltaPerfilDTO
    <DataMember(Name:="fisurado")> Public Property Fisurado As PDeltaPerfilDTO
End Class

<DataContract>
Public NotInheritable Class PDeltaPerfilDTO
    <DataMember(Name:="capturadoEn")> Public Property CapturadoEn As String
    <DataMember(Name:="x")> Public Property X As PuntoPDeltaDTO()
    <DataMember(Name:="y")> Public Property Y As PuntoPDeltaDTO()
End Class

<DataContract>
Public NotInheritable Class PuntoPDeltaDTO
    <DataMember(Name:="piso")> Public Property Piso As String
    <DataMember(Name:="elevacion")> Public Property Elevacion As Double?
    <DataMember(Name:="p_kN")> Public Property P_kN As Double?
    <DataMember(Name:="v_kN")> Public Property V_kN As Double?
    <DataMember(Name:="delta_m")> Public Property Delta_m As Double?
    <DataMember(Name:="alturaPiso_m")> Public Property AlturaPiso_m As Double?
    <DataMember(Name:="q")> Public Property Q As Double?
    <DataMember(Name:="veredicto")> Public Property Veredicto As String
    <DataMember(Name:="factorAmplificacion")> Public Property FactorAmplificacion As Double?
End Class
