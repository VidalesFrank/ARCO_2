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

    Public Const VERSION_SOPORTADA As String = "1.0"

    Private Sub New()
    End Sub

    ''' <summary>Lee el archivo y devuelve el DTO. Lanza InvalidOperationException si el
    ''' archivo no existe, no es JSON válido, o si schemaVersion ≠ VERSION_SOPORTADA.</summary>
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
        If v <> VERSION_SOPORTADA Then
            Throw New InvalidOperationException($"Esquema no soportado (schemaVersion = '{v}', ARCO espera '{VERSION_SOPORTADA}').")
        End If
        Return dto
    End Function

    ''' <summary>True si cParametrosSismicos ya tiene algún valor distinto del default.
    ''' La UI usa esto para preguntar antes de sobrescribir.</summary>
    Public Shared Function TieneDatosPrevios(ps As cParametrosSismicos) As Boolean
        If ps Is Nothing Then Return False
        Return ps.Aa > 0 OrElse ps.Av > 0 OrElse ps.Fa > 0 OrElse ps.Fv > 0 OrElse ps.CoefI > 0 _
               OrElse ps.R0 > 0 OrElse ps.PhiA > 0 OrElse ps.PhiP > 0 OrElse ps.PhiR > 0 _
               OrElse ps.H > 0 OrElse ps.Ct > 0 OrElse ps.Alpha > 0 OrElse ps.Cu > 0 _
               OrElse ps.T_el_X > 0 OrElse ps.T_el_Y > 0 OrElse ps.T_cr_X > 0 OrElse ps.T_cr_Y > 0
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

        Return n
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

<DataContract>
Public NotInheritable Class LocalizacionDTO
    <DataMember(Name:="municipio")> Public Property Municipio As String
    <DataMember(Name:="codigoDane")> Public Property CodigoDane As String
    <DataMember(Name:="zonaAmenaza")> Public Property ZonaAmenaza As String
End Class

<DataContract>
Public NotInheritable Class ZonificacionDTO
    <DataMember(Name:="Aa")> Public Property Aa As Double?
    <DataMember(Name:="Av")> Public Property Av As Double?
    <DataMember(Name:="Fa")> Public Property Fa As Double?
    <DataMember(Name:="Fv")> Public Property Fv As Double?
    <DataMember(Name:="tipoSuelo")> Public Property TipoSuelo As String
    <DataMember(Name:="coefI")> Public Property CoefI As Double?
    <DataMember(Name:="grupoUso")> Public Property GrupoUso As String
End Class

<DataContract>
Public NotInheritable Class SistemaDTO
    <DataMember(Name:="nde")> Public Property NDE As String
    <DataMember(Name:="descripcion")> Public Property Descripcion As String
    <DataMember(Name:="R0")> Public Property R0 As Double?
    <DataMember(Name:="phiA")> Public Property PhiA As Double?
    <DataMember(Name:="phiP")> Public Property PhiP As Double?
    <DataMember(Name:="phiR")> Public Property PhiR As Double?
    <DataMember(Name:="R")> Public Property R As Double?
End Class

<DataContract>
Public NotInheritable Class AlturaDTO
    <DataMember(Name:="H")> Public Property H As Double?
    <DataMember(Name:="unidad")> Public Property Unidad As String
    <DataMember(Name:="fuente")> Public Property Fuente As String
End Class

<DataContract>
Public NotInheritable Class PeriodoAproximadoDTO
    <DataMember(Name:="Ct")> Public Property Ct As Double?
    <DataMember(Name:="alpha")> Public Property Alpha As Double?
    <DataMember(Name:="Ta")> Public Property Ta As Double?
    <DataMember(Name:="Cu")> Public Property Cu As Double?
    <DataMember(Name:="CuTa")> Public Property CuTa As Double?
End Class

<DataContract>
Public NotInheritable Class PeriodosAnaliticosDTO
    <DataMember(Name:="T_el_X")> Public Property T_el_X As Double?
    <DataMember(Name:="T_el_Y")> Public Property T_el_Y As Double?
    <DataMember(Name:="T_cr_X")> Public Property T_cr_X As Double?
    <DataMember(Name:="T_cr_Y")> Public Property T_cr_Y As Double?
    <DataMember(Name:="fuenteElastico")> Public Property FuenteElastico As String
    <DataMember(Name:="fuenteAgrietado")> Public Property FuenteAgrietado As String
End Class
