Imports System.IO
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json
Imports ARCO.eNumeradores

''' <summary>
''' Importador de refuerzo existente desde el JSON "arco-refuerzo/1.0"
''' (ver <see cref="RefuerzoImportRootDTO"/> y docs en
''' C:\...\00_InsumosARCO\schema.json). El JSON empareja por Story|Label
''' con los frames (vigas) y objetos de columna que ARCO ya cargó de ETABS.
''' El importador NO modifica ETABS; solo vuelca el refuerzo en los objetos
''' en memoria del proyecto.
'''
''' Flujo:
'''   1. <see cref="Leer"/> abre el archivo y produce un DTO. Valida el
'''      <c>esquema</c> y la lista de campos obligatorios.
'''   2. <see cref="Emparejar"/> cruza el DTO con los frames/tramos del
'''      proyecto activo y produce un <see cref="RefuerzoImportResultado"/>
'''      con la decisión por elemento (importar / omitir / revisar).
'''   3. La UI muestra la vista previa y confirma.
'''   4. <see cref="Aplicar"/> vuelca el refuerzo en memoria y marca
'''      <c>Ref_Modificado = True</c> en los elementos que recibieron datos.
'''
''' Parser: <see cref="DataContractJsonSerializer"/> del GAC (misma decisión
''' que <see cref="ParametrosSismicosImportService"/>, commit 9e02f4a).
''' Para los diccionarios "barras" = {"#N": cantidad} se usa
''' <c>UseSimpleDictionaryFormat = True</c>.
''' </summary>
Public NotInheritable Class RefuerzoImportService

    Public Const ESQUEMA_SOPORTADO As String = "arco-refuerzo/1.0"

    ' Designaciones válidas que acepta el schema para "#N".
    Private Shared ReadOnly BarrasValidas As String() = {"#2", "#3", "#4", "#5", "#6", "#7", "#8", "#9", "#10", "#11", "#14", "#18"}
    Private Shared ReadOnly BarrasVigaARCO As String() = {"#2", "#3", "#4", "#5", "#6", "#7", "#8", "#9", "#10"}
    Private Shared ReadOnly BarrasColumnaARCO As String() = {"#2", "#3", "#4", "#5", "#6", "#7", "#8", "#10"}

    Private Sub New()
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Lectura y validación
    ' ─────────────────────────────────────────────────────────────────────

    ''' <summary>Lee y deserializa el JSON. Lanza <see cref="InvalidOperationException"/>
    ''' si el archivo no existe, no es JSON válido, o si el esquema no coincide.</summary>
    Public Shared Function Leer(path As String) As RefuerzoImportRootDTO
        If String.IsNullOrWhiteSpace(path) Then Throw New ArgumentNullException(NameOf(path))
        If Not File.Exists(path) Then Throw New FileNotFoundException("No se encontró el archivo.", path)
        Dim bytes = File.ReadAllBytes(path)
        Dim dto As RefuerzoImportRootDTO
        Try
            Dim ajustes As New DataContractJsonSerializerSettings With {.UseSimpleDictionaryFormat = True}
            Dim ser As New DataContractJsonSerializer(GetType(RefuerzoImportRootDTO), ajustes)
            Using ms As New MemoryStream(bytes)
                dto = CType(ser.ReadObject(ms), RefuerzoImportRootDTO)
            End Using
        Catch ex As SerializationException
            Throw New InvalidOperationException("El archivo no es JSON válido: " & ex.Message, ex)
        End Try
        If dto Is Nothing Then Throw New InvalidOperationException("El JSON está vacío.")
        Dim e = If(dto.Esquema, "")
        If e <> ESQUEMA_SOPORTADO Then
            Throw New InvalidOperationException(MensajeEsquemaNoSoportado(e))
        End If
        ValidarCamposObligatorios(dto)
        Return dto
    End Function

    ''' <summary>Mensaje de error del esquema no soportado. Si reconocemos el formato
    ''' intermedio del extractor (arco-refuerzo-vigas/*, arco-refuerzo-columnas/*),
    ''' explicamos que ARCO necesita el archivo FUSIONADO (E-0X_Refuerzo_ARCO.json).</summary>
    Private Shared Function MensajeEsquemaNoSoportado(esquemaRecibido As String) As String
        Dim base = $"Esquema no soportado (esquema = '{esquemaRecibido}', ARCO espera '{ESQUEMA_SOPORTADO}')."
        Dim e = If(esquemaRecibido, "").ToLowerInvariant()
        If e.StartsWith("arco-refuerzo-vigas/") OrElse e.StartsWith("arco-refuerzo-columnas/") Then
            base &= Environment.NewLine & Environment.NewLine &
                    "Ese archivo es un INTERMEDIO del extractor (solo vigas o solo columnas, antes de " &
                    "emparejar con ETABS). ARCO necesita el archivo FUSIONADO por estructura:" & Environment.NewLine &
                    "    E-0X_Refuerzo_ARCO.json" & Environment.NewLine &
                    "(uno por estructura E-01..E-06, con la lista de vigas + columnas ya emparejadas por Story|Label)."
        End If
        Return base
    End Function

    Private Shared Sub ValidarCamposObligatorios(dto As RefuerzoImportRootDTO)
        Dim faltan As New List(Of String)
        If String.IsNullOrWhiteSpace(dto.Proyecto) Then faltan.Add("proyecto")
        If String.IsNullOrWhiteSpace(dto.Estructura) Then faltan.Add("estructura")
        If dto.ModeloOrigen Is Nothing OrElse String.IsNullOrWhiteSpace(dto.ModeloOrigen.Etabs) Then faltan.Add("modelo_origen.etabs")
        If String.IsNullOrWhiteSpace(dto.Fecha) Then faltan.Add("fecha")
        If dto.Unidades Is Nothing Then faltan.Add("unidades")
        If dto.Vigas Is Nothing Then faltan.Add("vigas")
        If dto.Columnas Is Nothing Then faltan.Add("columnas")
        If faltan.Count > 0 Then
            Throw New InvalidOperationException("Faltan campos obligatorios: " & String.Join(", ", faltan))
        End If
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Emparejamiento
    ' ─────────────────────────────────────────────────────────────────────

    ''' <summary>Cruza el DTO con el proyecto activo. No escribe nada; solo
    ''' produce la decisión por elemento. Si <paramref name="proyecto"/> no tiene
    ''' frames o columnas cargados, devuelve un resultado con esas listas vacías
    ''' y los contadores en cero (la UI debe deshabilitarse antes).</summary>
    Public Shared Function Emparejar(dto As RefuerzoImportRootDTO, proyecto As Proyecto) As RefuerzoImportResultado
        Dim r As New RefuerzoImportResultado With {.Dto = dto}
        If dto Is Nothing OrElse proyecto Is Nothing Then Return r

        ' ── Vigas ───────────────────────────────────────────────────────
        Dim framesPorClave = IndexarFramesViga(proyecto)
        Dim clavesJsonV As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        If dto.Vigas IsNot Nothing Then
            For Each v In dto.Vigas
                Dim clave = NormalizarClave(v?.Story, v?.Label)
                If Not clavesJsonV.Add(clave) Then
                    r.Vigas.Add(New VigaMatchInfo With {.Dto = v, .Clave = clave,
                                                         .Accion = AccionImport.Omitir,
                                                         .Motivo = "duplicado en el JSON"})
                    Continue For
                End If
                Dim par As FrameVigaRef = Nothing
                framesPorClave.TryGetValue(clave, par)
                r.Vigas.Add(ClasificarViga(v, clave, par))
            Next
        End If
        r.VigasEnARCOSinJSON.AddRange(framesPorClave.Keys.Where(Function(k) Not clavesJsonV.Contains(k)).OrderBy(Function(k) k))

        ' ── Columnas ────────────────────────────────────────────────────
        Dim tramosPorClave = IndexarTramosColumna(proyecto)
        Dim clavesJsonC As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        If dto.Columnas IsNot Nothing Then
            For Each c In dto.Columnas
                Dim clave = NormalizarClave(c?.Story, c?.Label)
                If Not clavesJsonC.Add(clave) Then
                    r.Columnas.Add(New ColumnaMatchInfo With {.Dto = c, .Clave = clave,
                                                               .Accion = AccionImport.Omitir,
                                                               .Motivo = "duplicado en el JSON"})
                    Continue For
                End If
                Dim par As TramoColumnaRef = Nothing
                tramosPorClave.TryGetValue(clave, par)
                r.Columnas.Add(ClasificarColumna(c, clave, par))
            Next
        End If
        r.ColumnasEnARCOSinJSON.AddRange(tramosPorClave.Keys.Where(Function(k) Not clavesJsonC.Contains(k)).OrderBy(Function(k) k))

        ' ── Segunda pasada por ELEVACIÓN (tramos de ARCO sin entrada en el JSON) y
        '    tercera: completar con el tramo vecino lo que el plano no dio.
        Dim cotas = CalcularCotas(dto, tramosPorClave)
        EmparejarColumnasPorElevacion(r, tramosPorClave, dto.Columnas, cotas)
        CompletarConVecinos(r, tramosPorClave, cotas)

        Return r
    End Function

    Private Const TOLERANCIA_ELEVACION As Double = 0.01   ' 1 cm: cotas del plano suelen venir redondeadas

    ''' <summary>Un tramo del plano (rango de cotas) con las barras leídas en uno de los
    ''' extremos de una entrada del JSON.</summary>
    Private NotInheritable Class FuentePlano
        Public Dto As RefuerzoColumnaDTO
        Public Extremo As RefuerzoExtremoColumnaDTO
        Public Inf As Double
        Public Sup As Double
    End Class

    ''' <summary>
    ''' Segunda pasada: para cada tramo de ARCO sin entrada Story|Label en el JSON busca,
    ''' en la MISMA columna, qué tramo del plano cubre cada extremo (Bottom y Top por
    ''' separado). El empalme del plano casi nunca cae en un nivel de ETABS, por eso no se
    ''' exige que un solo tramo del plano cubra el elemento completo.
    ''' </summary>
    Private Shared Sub EmparejarColumnasPorElevacion(r As RefuerzoImportResultado,
                                                      tramosPorClave As Dictionary(Of String, TramoColumnaRef),
                                                      jsonColumnas As List(Of RefuerzoColumnaDTO),
                                                      cotas As Dictionary(Of Tramo_Columna, RangoCotas))
        For Each c In r.Columnas
            If String.IsNullOrEmpty(c.MatchTipo) AndAlso c.Tramo IsNot Nothing Then c.MatchTipo = "Story|Label"
        Next
        If jsonColumnas Is Nothing OrElse r.ColumnasEnARCOSinJSON.Count = 0 Then Return

        Dim porLabel = jsonColumnas.Where(Function(c) c IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(c.Label)) _
                                   .GroupBy(Function(c) c.Label.Trim(), StringComparer.OrdinalIgnoreCase) _
                                   .ToDictionary(Function(g) g.Key, Function(g) FuentesDePlano(g), StringComparer.OrdinalIgnoreCase)

        For Each clave In r.ColumnasEnARCOSinJSON.ToList()
            Dim par As TramoColumnaRef = Nothing
            If Not tramosPorClave.TryGetValue(clave, par) Then Continue For
            Dim rango As RangoCotas = Nothing
            If Not cotas.TryGetValue(par.Tramo, rango) Then Continue For
            Dim fuentes As List(Of FuentePlano) = Nothing
            If Not porLabel.TryGetValue(par.Columna.Name_Elemento.Trim(), fuentes) Then Continue For

            ' Se evalúa un punto apenas adentro de cada extremo: justo en la cota de empalme
            ' se tocan dos tramos del plano y solo uno está dentro del elemento.
            Dim dentro = Math.Min(0.05, (rango.Sup - rango.Inf) / 4)
            Dim cubrenInf = FuentesEnCota(fuentes, rango.Inf + dentro)
            Dim cubrenSup = FuentesEnCota(fuentes, rango.Sup - dentro)
            If cubrenInf.Count = 0 AndAlso cubrenSup.Count = 0 Then Continue For

            Dim fInf = cubrenInf.FirstOrDefault()
            Dim fSup = cubrenSup.FirstOrDefault()
            Dim fEst = If(FuentesEnCota(fuentes, (rango.Inf + rango.Sup) / 2).FirstOrDefault(), If(fInf, fSup))
            Dim usadas = {fInf, fSup}.Where(Function(f) f IsNot Nothing).ToList()

            Dim info As New ColumnaMatchInfo With {
                .Clave = clave, .Columna = par.Columna, .Tramo = par.Tramo,
                .MatchTipo = "Elevacion", .Accion = AccionImport.Importar,
                .Dto = New RefuerzoColumnaDTO With {
                    .Story = par.Tramo.Piso, .Label = par.Columna.Name_Elemento, .Clave = clave,
                    .CotaInfM = rango.Inf, .CotaSupM = rango.Sup,
                    .SeccionPlano = fEst.Dto.SeccionPlano, .Estribos = fEst.Dto.Estribos,
                    .Bottom = fInf?.Extremo, .Top = fSup?.Extremo,
                    .MatchQuality = CalidadPorElevacion(fInf, fSup),
                    .Confianza = PeorConfianza(usadas.Select(Function(f) If(f.Extremo.Confianza, f.Dto.Confianza))),
                    .Notas = New List(Of String) From {"emparejado por cotas: " & DescribirCobertura(fInf, fSup)},
                    .ReferenciaPlano = fEst.Dto.ReferenciaPlano}}
            info.BarrasNoImportables = TieneBarraNoImportable(info.Dto.Top?.Barras) OrElse TieneBarraNoImportable(info.Dto.Bottom?.Barras)

            If info.Dto.MatchQuality = "ambiguo" Then
                info.Accion = AccionImport.Revisar
                info.Motivo = "match_quality = ambiguo"
            ElseIf HayBarrasDistintas(cubrenInf) OrElse HayBarrasDistintas(cubrenSup) Then
                info.Accion = AccionImport.Revisar
                info.Motivo = "ambigüedad por elevación: varios tramos del plano con barras distintas cubren este subnivel"
            End If
            r.Columnas.Add(info)
            r.ColumnasEnARCOSinJSON.Remove(clave)
        Next
    End Sub

    Private Shared Function FuentesDePlano(dtos As IEnumerable(Of RefuerzoColumnaDTO)) As List(Of FuentePlano)
        Dim lista As New List(Of FuentePlano)
        For Each d In dtos
            For Each ext In {d.Bottom, d.Top}
                Dim tp = ext?.TramoPlano
                If tp Is Nothing OrElse Not tp.NivelInfM.HasValue OrElse Not tp.NivelSupM.HasValue Then Continue For
                lista.Add(New FuentePlano With {.Dto = d, .Extremo = ext,
                                                .Inf = Math.Min(tp.NivelInfM.Value, tp.NivelSupM.Value),
                                                .Sup = Math.Max(tp.NivelInfM.Value, tp.NivelSupM.Value)})
            Next
        Next
        Return lista
    End Function

    ''' <summary>Tramos del plano que contienen la cota z, primero los que sí tienen barras leídas.</summary>
    Private Shared Function FuentesEnCota(fuentes As List(Of FuentePlano), z As Double) As List(Of FuentePlano)
        Return fuentes.Where(Function(f) z >= f.Inf - TOLERANCIA_ELEVACION AndAlso z <= f.Sup + TOLERANCIA_ELEVACION) _
                      .OrderBy(Function(f) If(TieneBarras(f.Extremo.Barras), 0, 1)).ToList()
    End Function

    ' Un mismo tramo del plano aparece repetido cuando el JSON lo repartió en varios objetos
    ' ("dividido"): eso NO es ambigüedad. Solo lo es si las barras leídas difieren.
    Private Shared Function HayBarrasDistintas(fuentes As List(Of FuentePlano)) As Boolean
        Return fuentes.Where(Function(f) TieneBarras(f.Extremo.Barras)) _
                      .Select(Function(f) TextoBarras(f.Extremo.Barras)).Distinct().Count() > 1
    End Function

    Private Shared Function CalidadPorElevacion(fInf As FuentePlano, fSup As FuentePlano) As String
        For Each q In {"ambiguo", "parcial", "por_coordenadas"}
            If String.Equals(fInf?.Dto.MatchQuality, q, StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(fSup?.Dto.MatchQuality, q, StringComparison.OrdinalIgnoreCase) Then Return q
        Next
        If fInf IsNot Nothing AndAlso fSup IsNot Nothing AndAlso fInf.Inf = fSup.Inf AndAlso fInf.Sup = fSup.Sup Then Return "dividido"
        Return "compuesto"
    End Function

    Private Shared Function PeorConfianza(valores As IEnumerable(Of String)) As String
        Dim lista = valores.Select(Function(v) If(v, "").ToLowerInvariant()).ToList()
        For Each c In {"baja", "media", "alta"}
            If lista.Contains(c) Then Return c
        Next
        Return Nothing
    End Function

    Private Shared Function DescribirCobertura(fInf As FuentePlano, fSup As FuentePlano) As String
        Return "Bottom = " & DescribirFuente(fInf) & ", Top = " & DescribirFuente(fSup)
    End Function

    Private Shared Function DescribirFuente(f As FuentePlano) As String
        If f Is Nothing Then Return "sin tramo en el plano"
        Dim inv = Globalization.CultureInfo.InvariantCulture
        Return "plano " & f.Inf.ToString("+0.00;-0.00;0.00", inv) & " a " & f.Sup.ToString("+0.00;-0.00;0.00", inv)
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Cotas de los tramos de ARCO
    ' ─────────────────────────────────────────────────────────────────────

    Private NotInheritable Class RangoCotas
        Public Inf As Double
        Public Sup As Double
    End Class

    ''' <summary>
    ''' Cota inferior y superior de cada tramo. <c>Tramo_Columna.Coordenadas</c> no la llena
    ''' ningún flujo de importación y el módulo de columnas suele no tener Joints, así que la
    ''' fuente normal es <c>modelo_origen.pisos</c> del JSON. Para un piso que no está en el
    ''' JSON se lee la cota de su nombre ("P00_(N-0.30)", "N-5.00"). El tramo va del nivel de
    ''' su piso al nivel inmediatamente inferior.
    ''' </summary>
    Private Shared Function CalcularCotas(dto As RefuerzoImportRootDTO,
                                          tramosPorClave As Dictionary(Of String, TramoColumnaRef)) As Dictionary(Of Tramo_Columna, RangoCotas)
        Dim niveles As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)
        If dto.ModeloOrigen?.Pisos IsNot Nothing Then
            For Each p In dto.ModeloOrigen.Pisos
                If p IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(p.Story) AndAlso p.NivelM.HasValue Then niveles(p.Story.Trim()) = p.NivelM.Value
            Next
        End If
        For Each par In tramosPorClave.Values
            Dim piso = par.Tramo.Piso.Trim()
            Dim cota = CotaDesdeNombre(piso)
            If Not niveles.ContainsKey(piso) AndAlso cota.HasValue Then niveles(piso) = cota.Value
        Next

        Dim porClaveJson As New Dictionary(Of String, RefuerzoColumnaDTO)(StringComparer.OrdinalIgnoreCase)
        If dto.Columnas IsNot Nothing Then
            For Each c In dto.Columnas
                If c IsNot Nothing Then porClaveJson(NormalizarClave(c.Story, c.Label)) = c
            Next
        End If

        Dim d As New Dictionary(Of Tramo_Columna, RangoCotas)
        For Each kv In tramosPorClave
            Dim t = kv.Value.Tramo
            Dim co = t.Coordenadas
            If co IsNot Nothing AndAlso co.Zi <> co.Zf Then
                d(t) = New RangoCotas With {.Inf = Math.Min(co.Zi, co.Zf), .Sup = Math.Max(co.Zi, co.Zf)}
                Continue For
            End If
            Dim cj As RefuerzoColumnaDTO = Nothing
            If porClaveJson.TryGetValue(kv.Key, cj) AndAlso cj.CotaInfM.HasValue AndAlso cj.CotaSupM.HasValue Then
                d(t) = New RangoCotas With {.Inf = cj.CotaInfM.Value, .Sup = cj.CotaSupM.Value}
                Continue For
            End If
            Dim nivel As Double
            If Not niveles.TryGetValue(t.Piso.Trim(), nivel) Then Continue For
            Dim tope = nivel
            Dim debajo = niveles.Values.Where(Function(z) z < tope - TOLERANCIA_ELEVACION).ToList()
            If debajo.Count = 0 Then Continue For
            d(t) = New RangoCotas With {.Inf = debajo.Max(), .Sup = tope}
        Next
        Return d
    End Function

    Private Shared Function CotaDesdeNombre(piso As String) As Double?
        Dim m = Text.RegularExpressions.Regex.Match(piso, "N\s*([+-]\s*\d+(?:[.,]\d+)?)", Text.RegularExpressions.RegexOptions.IgnoreCase)
        Dim z As Double
        If m.Success AndAlso Double.TryParse(m.Groups(1).Value.Replace(" ", "").Replace(",", "."), Globalization.NumberStyles.Float,
                                             Globalization.CultureInfo.InvariantCulture, z) Then Return z
        Return Nothing
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Completar con el tramo vecino lo que el plano no dio
    ' ─────────────────────────────────────────────────────────────────────

    ''' <summary>
    ''' Criterio del ingeniero (2026-12-10): extremo sin barras leídas → las del tramo de
    ''' ARRIBA aunque reduzca; si arriba no hay, las de abajo. Sin ramas (o sin estribos) →
    ''' las del tramo de ABAJO; si abajo no hay, las de arriba.
    '''
    ''' Solo se proponen valores (<c>Completar*</c>); se escriben si la opción
    ''' <see cref="RefuerzoImportOpciones.CompletarConVecino"/> está activa. Un tramo que el
    ''' plano no trae se completa únicamente si queda ENTRE dos tramos con dato: no se
    ''' extrapola refuerzo por encima ni por debajo de lo que muestra el plano.
    ''' </summary>
    Private Shared Sub CompletarConVecinos(r As RefuerzoImportResultado,
                                            tramosPorClave As Dictionary(Of String, TramoColumnaRef),
                                            cotas As Dictionary(Of Tramo_Columna, RangoCotas))
        Dim infoPorTramo As New Dictionary(Of Tramo_Columna, ColumnaMatchInfo)
        For Each c In r.Columnas
            If c.Tramo IsNot Nothing AndAlso Not infoPorTramo.ContainsKey(c.Tramo) Then infoPorTramo(c.Tramo) = c
        Next

        For Each grupo In tramosPorClave.GroupBy(Function(kv) kv.Value.Columna).ToList()
            ' Sin cotas no se sabe qué tramo está arriba: no se completa la columna.
            If grupo.Any(Function(kv) Not cotas.ContainsKey(kv.Value.Tramo)) Then Continue For
            Dim tramos = grupo.OrderBy(Function(kv) cotas(kv.Value.Tramo).Sup).ToList()

            Dim infos(tramos.Count - 1) As ColumnaMatchInfo
            For n = 0 To tramos.Count - 1
                infoPorTramo.TryGetValue(tramos(n).Value.Tramo, infos(n))
            Next
            ' Un tramo en "Revisar" no aporta dato a sus vecinos ni recibe.
            Dim sirve = Function(t As Integer) infos(t) IsNot Nothing AndAlso infos(t).Accion = AccionImport.Importar

            ' Extremos en orden de altura: 2t = Bottom del tramo t, 2t+1 = Top.
            Dim leidas(tramos.Count * 2 - 1) As Dictionary(Of String, Integer)
            For n = 0 To tramos.Count - 1
                If Not sirve(n) Then Continue For
                If TieneBarras(infos(n).Dto?.Bottom?.Barras) Then leidas(n * 2) = infos(n).Dto.Bottom.Barras
                If TieneBarras(infos(n).Dto?.Top?.Barras) Then leidas(n * 2 + 1) = infos(n).Dto.Top.Barras
            Next
            Dim conBarras = Enumerable.Range(0, leidas.Length).Where(Function(e) leidas(e) IsNot Nothing).ToList()
            Dim conRamas = Enumerable.Range(0, tramos.Count).Where(Function(t) sirve(t) AndAlso TieneRamas(infos(t).Dto?.Estribos)).ToList()
            Dim conEstribo = Enumerable.Range(0, tramos.Count).Where(Function(t) sirve(t) AndAlso Not String.IsNullOrWhiteSpace(infos(t).Dto?.Estribos?.Barra)).ToList()

            For n = 0 To tramos.Count - 1
                Dim idx = n
                Dim info = infos(idx)
                Dim esNuevo = info Is Nothing
                If esNuevo Then
                    If Not (conBarras.Any(Function(e) e < idx * 2) AndAlso conBarras.Any(Function(e) e > idx * 2 + 1)) Then Continue For
                    info = New ColumnaMatchInfo With {
                        .Clave = tramos(idx).Key, .Columna = tramos(idx).Value.Columna, .Tramo = tramos(idx).Value.Tramo,
                        .MatchTipo = "Vecino", .Accion = AccionImport.Importar,
                        .Dto = New RefuerzoColumnaDTO With {.Story = tramos(idx).Value.Tramo.Piso, .Label = tramos(idx).Value.Columna.Name_Elemento}}
                ElseIf info.Accion <> AccionImport.Importar Then
                    Continue For
                End If

                Dim fuentes As New List(Of ColumnaMatchInfo)
                Dim origen As New List(Of String)
                For Each extremo In {idx * 2, idx * 2 + 1}
                    If leidas(extremo) IsNot Nothing OrElse conBarras.Count = 0 Then Continue For
                    Dim ext = extremo
                    Dim arriba = conBarras.Where(Function(e) e > ext).ToList()
                    Dim fte = If(arriba.Count > 0, arriba.First(), conBarras.Last())
                    Dim esBottom = (ext Mod 2 = 0)
                    If esBottom Then info.CompletarBottom = leidas(fte) Else info.CompletarTop = leidas(fte)
                    If TieneBarraNoImportable(leidas(fte)) Then info.BarrasNoImportables = True
                    fuentes.Add(infos(fte \ 2))
                    origen.Add($"{If(esBottom, "Bottom", "Top")} = {TextoBarras(leidas(fte))} de {tramos(fte \ 2).Value.Tramo.Piso}")
                Next

                If String.IsNullOrWhiteSpace(info.Dto?.Estribos?.Barra) AndAlso conEstribo.Count > 0 Then
                    Dim fte = VecinoDeAbajoPrimero(conEstribo, idx)
                    info.CompletarEstribos = infos(fte).Dto.Estribos
                    fuentes.Add(infos(fte))
                    origen.Add("estribos de " & tramos(fte).Value.Tramo.Piso)
                End If
                If Not TieneRamas(info.Dto?.Estribos) AndAlso conRamas.Count > 0 Then
                    Dim fte = VecinoDeAbajoPrimero(conRamas, idx)
                    info.CompletarRamas = infos(fte).Dto.Estribos
                    fuentes.Add(infos(fte))
                    origen.Add("ramas de " & tramos(fte).Value.Tramo.Piso)
                End If

                If origen.Count = 0 Then Continue For
                info.OrigenCompletado = String.Join("; ", origen)
                If esNuevo Then
                    ' Hereda la peor calidad y confianza de sus fuentes para que respete los mismos filtros.
                    info.Dto.Confianza = PeorConfianza(fuentes.Select(Function(x) x.Dto_Confianza))
                    Dim dudosa = fuentes.Select(Function(x) x.Dto_MatchQuality.ToLowerInvariant()).FirstOrDefault(Function(q) q = "parcial" OrElse q = "por_coordenadas")
                    info.Dto.MatchQuality = If(dudosa, "vecino")
                    info.Dto.ReferenciaPlano = fuentes(0).Dto?.ReferenciaPlano
                    r.Columnas.Add(info)
                    r.ColumnasEnARCOSinJSON.Remove(info.Clave)
                End If
            Next
        Next
    End Sub

    Private Shared Function VecinoDeAbajoPrimero(conDato As List(Of Integer), i As Integer) As Integer
        Dim abajo = conDato.Where(Function(q) q < i).ToList()
        Return If(abajo.Count > 0, abajo.Last(), conDato.First())
    End Function

    Private Shared Function TieneBarras(barras As Dictionary(Of String, Integer)) As Boolean
        Return barras IsNot Nothing AndAlso barras.Values.Any(Function(n) n > 0)
    End Function

    Private Shared Function TieneRamas(e As RefuerzoEstribosColumnaDTO) As Boolean
        Return e IsNot Nothing AndAlso e.RamasLargo.HasValue AndAlso e.RamasCorto.HasValue
    End Function

    ''' <summary>"12#6 + 4#8", ordenado por calibre (sirve también para comparar armados).</summary>
    Public Shared Function TextoBarras(barras As Dictionary(Of String, Integer)) As String
        If Not TieneBarras(barras) Then Return "—"
        Return String.Join(" + ", barras.Where(Function(kv) kv.Value > 0) _
                                        .OrderBy(Function(kv) Val(kv.Key.Replace("#", ""))) _
                                        .Select(Function(kv) kv.Value & kv.Key))
    End Function

    Private Shared Function NormalizarClave(story As String, label As String) As String
        Return If(story, "").Trim() & "|" & If(label, "").Trim()
    End Function

    Private Shared Function IndexarFramesViga(proyecto As Proyecto) As Dictionary(Of String, FrameVigaRef)
        Dim d As New Dictionary(Of String, FrameVigaRef)(StringComparer.OrdinalIgnoreCase)
        Dim vigas = proyecto?.Elementos?.Vigas?.Vigas
        If vigas Is Nothing Then Return d
        For Each viga In vigas
            If viga?.Frames Is Nothing Then Continue For
            For Each f In viga.Frames
                If f Is Nothing OrElse String.IsNullOrWhiteSpace(f.ObjectLabel) Then Continue For
                If Not f.ObjectLabel.StartsWith("B", StringComparison.OrdinalIgnoreCase) Then Continue For
                Dim clave = NormalizarClave(f.Story, f.ObjectLabel)
                If Not d.ContainsKey(clave) Then d(clave) = New FrameVigaRef With {.Viga = viga, .Frame = f}
            Next
        Next
        Return d
    End Function

    Private Shared Function IndexarTramosColumna(proyecto As Proyecto) As Dictionary(Of String, TramoColumnaRef)
        Dim d As New Dictionary(Of String, TramoColumnaRef)(StringComparer.OrdinalIgnoreCase)
        Dim cols = proyecto?.Elementos?.Columnas?.Lista_Columnas
        If cols Is Nothing Then Return d
        For Each col In cols
            If col?.Lista_Tramos_Columnas Is Nothing OrElse String.IsNullOrWhiteSpace(col.Name_Elemento) Then Continue For
            For Each t In col.Lista_Tramos_Columnas
                If t Is Nothing OrElse String.IsNullOrWhiteSpace(t.Piso) Then Continue For
                Dim clave = NormalizarClave(t.Piso, col.Name_Elemento)
                If Not d.ContainsKey(clave) Then d(clave) = New TramoColumnaRef With {.Columna = col, .Tramo = t}
            Next
        Next
        Return d
    End Function

    Private Shared Function ClasificarViga(v As RefuerzoVigaDTO, clave As String, par As FrameVigaRef) As VigaMatchInfo
        Dim info As New VigaMatchInfo With {.Dto = v, .Clave = clave}
        If par IsNot Nothing Then info.Viga = par.Viga : info.Frame = par.Frame
        If par Is Nothing OrElse par.Frame Is Nothing Then
            info.Accion = AccionImport.Omitir
            info.Motivo = "no existe en ARCO"
            Return info
        End If
        Dim mq = If(v?.MatchQuality, "").ToLowerInvariant()
        If mq = "ambiguo" Then
            info.Accion = AccionImport.Revisar
            info.Motivo = "match_quality = ambiguo"
            Return info
        End If
        info.Accion = AccionImport.Importar
        Return info
    End Function

    Private Shared Function ClasificarColumna(c As RefuerzoColumnaDTO, clave As String, par As TramoColumnaRef) As ColumnaMatchInfo
        Dim info As New ColumnaMatchInfo With {.Dto = c, .Clave = clave}
        If par IsNot Nothing Then info.Columna = par.Columna : info.Tramo = par.Tramo
        If par Is Nothing Then
            info.Accion = AccionImport.Omitir
            info.Motivo = "no existe en ARCO"
            Return info
        End If
        Dim mq = If(c?.MatchQuality, "").ToLowerInvariant()
        If mq = "ambiguo" Then
            info.Accion = AccionImport.Revisar
            info.Motivo = "match_quality = ambiguo"
            Return info
        End If
        ' Chequeo de barras no importables (#9/#11): se marca pero se importa el resto.
        If TieneBarraNoImportable(c?.Top?.Barras) OrElse TieneBarraNoImportable(c?.Bottom?.Barras) Then
            info.BarrasNoImportables = True
        End If
        info.Accion = AccionImport.Importar
        Return info
    End Function

    Private Shared Function TieneBarraNoImportable(barras As Dictionary(Of String, Integer)) As Boolean
        If barras Is Nothing Then Return False
        For Each kv In barras
            If Not BarrasColumnaARCO.Contains(kv.Key) Then Return True
        Next
        Return False
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Aplicación (vuelca refuerzo en memoria)
    ' ─────────────────────────────────────────────────────────────────────

    ''' <summary>Vuelca el refuerzo en los objetos del proyecto según el
    ''' resultado del emparejamiento y las opciones del usuario. Devuelve
    ''' estadísticas (vigas aplicadas, columnas aplicadas, celdas sobrescritas,
    ''' etc.).</summary>
    Public Shared Function Aplicar(resultado As RefuerzoImportResultado,
                                    opciones As RefuerzoImportOpciones) As RefuerzoImportEstadisticas
        Return Aplicar(resultado, opciones, proyecto:=Nothing)
    End Function

    ''' <summary>
    ''' Como la sobrecarga anterior, pero recibe el proyecto activo para disparar
    ''' automáticamente los derivados (área, cuantía, posición de barras) por tramo
    ''' y el cálculo completo por columna (DI biaxial, cortante, confinamiento, ALR)
    ''' al terminar — equivalente a abrir Form_02_00_PagInfoColumnas, pulsar Agregar
    ''' en cada columna y después Calcular. Sin combinaciones de diseño configuradas
    ''' el DI/cortante se omite y se agrega un aviso a <see cref="RefuerzoImportEstadisticas.AvisoRecalculo"/>.
    ''' </summary>
    Public Shared Function Aplicar(resultado As RefuerzoImportResultado,
                                    opciones As RefuerzoImportOpciones,
                                    proyecto As Proyecto) As RefuerzoImportEstadisticas
        Dim st As New RefuerzoImportEstadisticas
        If resultado Is Nothing OrElse opciones Is Nothing Then Return st

        For Each m In resultado.Vigas
            If Not DebeAplicar(m, opciones) Then Continue For
            Dim n = AplicarAViga(m, opciones, st)
            If n > 0 Then
                m.Frame.Ref_Modificado = True
                m.Frame.MatchQuality = m.Dto?.MatchQuality
                m.Frame.Confianza = m.Dto?.Confianza
                Dim rotulo = If(m.Dto?.ReferenciaPlano?.Rotulo, "")
                If String.IsNullOrWhiteSpace(m.Frame.NombrePlano_Rotulo) AndAlso Not String.IsNullOrWhiteSpace(rotulo) Then
                    m.Frame.NombrePlano_Rotulo = rotulo
                End If
                ' Propagar al nivel VIGA: NombrePlano es lo que la UI muestra en la lista
                ' (cViga.NombreDisplay usa NombrePlano antes que el Nombre autogenerado).
                ' Respetar NombreManualEditado — si el ingeniero ya tipeó un nombre, no pisarlo.
                If m.Viga IsNot Nothing AndAlso Not m.Viga.NombreManualEditado AndAlso
                   Not String.IsNullOrWhiteSpace(rotulo) AndAlso
                   (String.IsNullOrWhiteSpace(m.Viga.NombrePlano) OrElse opciones.SobrescribirConValor) Then
                    m.Viga.NombrePlano = rotulo
                End If
                st.VigasAplicadas += 1
            End If
        Next

        Dim columnasAplicadas As New HashSet(Of Columna)   ' para deduplicar tramos de la misma columna en el recálculo
        ' Lo editado a mano se decide ANTES de escribir: Ref_Modificado es de toda la columna y el
        ' primer tramo importado la marca, con lo que los demás pisos quedaban "protegidos".
        Dim editadasAMano As New HashSet(Of Columna)(
            resultado.Columnas.Where(Function(c) c.Columna IsNot Nothing AndAlso c.Columna.Ref_Modificado).Select(Function(c) c.Columna))
        For Each m In resultado.Columnas
            If Not DebeAplicar(m, opciones) Then Continue For
            Dim n = AplicarAColumna(m, opciones, editadasAMano.Contains(m.Columna), st)
            If n > 0 Then
                m.Columna.Ref_Modificado = True
                ' Derivados por tramo (As, cuantía, Lista_Detalles_Refuerzo, Ash_Col_*, etc.):
                ' lo que hace Button1_Click tras volcar la grilla. Imprescindible para que
                ' la UI vea las barras distribuidas y para que el DI (Button2) tenga datos.
                ColumnaService.CalcularDerivadosRefuerzo(m.Tramo)
                columnasAplicadas.Add(m.Columna)
                m.Columna.MatchQuality = m.Dto?.MatchQuality
                m.Columna.Confianza = m.Dto?.Confianza
                Dim rotuloCol = If(m.Dto?.ReferenciaPlano?.Columna, "")
                If String.IsNullOrWhiteSpace(m.Columna.NombrePlano_Columna) AndAlso Not String.IsNullOrWhiteSpace(rotuloCol) Then
                    m.Columna.NombrePlano_Columna = rotuloCol
                End If
                ' Propagar al Name_Label de la columna (lo que la UI muestra en la lista) si el
                ' usuario NO lo había renombrado todavía (sigue igual al Name_Elemento de ETABS).
                If Not String.IsNullOrWhiteSpace(rotuloCol) AndAlso
                   (String.IsNullOrEmpty(m.Columna.Name_Label) OrElse
                    String.Equals(m.Columna.Name_Label, m.Columna.Name_Elemento, StringComparison.OrdinalIgnoreCase) OrElse
                    opciones.SobrescribirConValor) Then
                    m.Columna.Name_Label = rotuloCol
                End If
                st.ColumnasAplicadas += 1
                If opciones.CompletarConVecino AndAlso Not String.IsNullOrEmpty(m.OrigenCompletado) Then st.TramosCompletados += 1
            End If
        Next

        ' Tramos que siguen sin barras: que el ingeniero no se entere en el diagrama de interacción.
        Dim columnas As IEnumerable(Of Columna) = proyecto?.Elementos?.Columnas?.Lista_Columnas
        If columnas Is Nothing Then columnas = resultado.Columnas.Where(Function(c) c.Columna IsNot Nothing).Select(Function(c) c.Columna).Distinct()
        For Each col In columnas.Where(Function(c) c?.Lista_Tramos_Columnas IsNot Nothing)
            For Each t In col.Lista_Tramos_Columnas
                If EstaVacio(t.Refuerzo_Col_Top) OrElse EstaVacio(t.Refuerzo_Col_Bottom) Then
                    st.TramosSinBarras.Add($"{If(String.IsNullOrWhiteSpace(col.Name_Label), col.Name_Elemento, col.Name_Label)} · {t.Piso}")
                End If
            Next
        Next

        ' Recálculo completo por columna (DI, cortante, confinamiento, ALR). Se omite
        ' si el proyecto no tiene combinaciones de diseño seleccionadas — FuncionDiagramaColumna
        ' las necesita; sin ellas el Bresler no produce factor.
        If proyecto IsNot Nothing AndAlso columnasAplicadas.Count > 0 Then
            Dim combosD = proyecto?.Elementos?.Columnas?.ListA_Combinaciones_Design
            Dim faltaCombos = (combosD Is Nothing OrElse combosD.Count = 0)
            For Each col In columnasAplicadas
                Try
                    ColumnaService.RecalcularColumnaCompleta(col, proyecto)
                    st.ColumnasRecalculadas += 1
                Catch ex As Exception
                    Logger.Error(ex, "RefuerzoImportService.Aplicar.Recalcular", col.Name_Elemento)
                End Try
            Next
            If faltaCombos Then
                st.AvisoRecalculo = "⚠ El diagrama de interacción y el cortante no se calcularon: no hay combinaciones de diseño seleccionadas. Elige combinaciones en el módulo de columnas y pulsa Calcular."
            End If
        End If

        Return st
    End Function

    Private Shared Function DebeAplicar(m As MatchInfoBase, opciones As RefuerzoImportOpciones) As Boolean
        Return m.Accion = AccionImport.Importar AndAlso MotivoExclusion(m, opciones) = ""
    End Function

    ''' <summary>Por qué un elemento importable queda por fuera con las opciones actuales, o "" si
    ''' se importa. La vista previa lo muestra: lo que se omite tiene que verse.</summary>
    Public Shared Function MotivoExclusion(m As MatchInfoBase, opciones As RefuerzoImportOpciones) As String
        Dim mq = If(m.Dto_MatchQuality, "").ToLowerInvariant()
        Dim conf = If(m.Dto_Confianza, "").ToLowerInvariant()
        If (mq = "por_coordenadas" OrElse mq = "parcial") AndAlso Not opciones.IncluirPorCoordenadasYParcial Then Return mq
        If conf = "baja" AndAlso Not opciones.IncluirConfianzaBaja Then Return "confianza baja"
        If m.MatchTipo = "Vecino" AndAlso Not opciones.CompletarConVecino Then Return "sin dato en el plano"
        Return ""
    End Function

    ' ── Vigas ────────────────────────────────────────────────────────────

    Private Shared Function AplicarAViga(m As VigaMatchInfo, opciones As RefuerzoImportOpciones,
                                          st As RefuerzoImportEstadisticas) As Integer
        If m.Frame Is Nothing OrElse m.Dto?.Zonas Is Nothing Then Return 0
        Dim respetarRefMod = m.Frame.Ref_Modificado AndAlso Not opciones.SobrescribirRefModificado
        Dim n As Integer = 0
        n += AplicarZonaViga(m.Frame, PosicionTramoViga.Izquierda, m.Dto.Zonas.Izq, opciones, respetarRefMod, st)
        n += AplicarZonaViga(m.Frame, PosicionTramoViga.Centro, m.Dto.Zonas.Centro, opciones, respetarRefMod, st)
        n += AplicarZonaViga(m.Frame, PosicionTramoViga.Derecha, m.Dto.Zonas.Der, opciones, respetarRefMod, st)
        Return n
    End Function

    Private Shared Function AplicarZonaViga(frame As cFrame, pos As PosicionTramoViga, zona As RefuerzoZonaDTO,
                                             opciones As RefuerzoImportOpciones, respetarRefMod As Boolean,
                                             st As RefuerzoImportEstadisticas) As Integer
        If zona Is Nothing Then Return 0
        Dim n As Integer = 0
        ' Longitudinal superior
        If zona.Superior IsNot Nothing AndAlso zona.Superior.Count > 0 Then
            Dim actual = BuscarOCrear(frame.RefuerzoSuperior, frame.ObjectLabel, pos)
            n += FusionarBarras(actual.Barras, zona.Superior, opciones, respetarRefMod, st)
        End If
        ' Longitudinal inferior
        If zona.Inferior IsNot Nothing AndAlso zona.Inferior.Count > 0 Then
            Dim actual = BuscarOCrear(frame.RefuerzoInferior, frame.ObjectLabel, pos)
            n += FusionarBarras(actual.Barras, zona.Inferior, opciones, respetarRefMod, st)
        End If
        ' Transversal
        If zona.Estribos IsNot Nothing Then
            n += AplicarEstribosViga(frame, pos, zona.Estribos, opciones, respetarRefMod, st)
        End If
        Return n
    End Function

    Private Shared Function BuscarOCrear(lista As List(Of cRefuerzoTramo), frameLabel As String,
                                          pos As PosicionTramoViga) As cRefuerzoTramo
        Dim exist = lista.FirstOrDefault(Function(x) x IsNot Nothing AndAlso x.Posicion = pos)
        If exist IsNot Nothing Then Return exist
        Dim nuevo As New cRefuerzoTramo With {.Frame = frameLabel, .Posicion = pos}
        lista.Add(nuevo)
        Return nuevo
    End Function

    Private Shared Function FusionarBarras(destino As Dictionary(Of String, Integer),
                                            origen As Dictionary(Of String, Integer),
                                            opciones As RefuerzoImportOpciones,
                                            respetarRefMod As Boolean,
                                            st As RefuerzoImportEstadisticas) As Integer
        If destino Is Nothing OrElse origen Is Nothing Then Return 0
        Dim n As Integer = 0
        Dim destinoEstabaVacio = destino.Values.All(Function(c) c = 0) OrElse destino.Count = 0
        For Each kv In origen
            If Not BarrasVigaARCO.Contains(kv.Key) Then
                st.CeldasNoImportables += 1
                Continue For
            End If
            Dim valorActual As Integer = 0
            destino.TryGetValue(kv.Key, valorActual)
            Dim puedeEscribir = valorActual = 0 OrElse destinoEstabaVacio
            If Not puedeEscribir Then
                If respetarRefMod Then Continue For
                If Not opciones.SobrescribirConValor Then Continue For
                st.CeldasSobrescritas += 1
            End If
            destino(kv.Key) = kv.Value
            n += 1
        Next
        Return n
    End Function

    Private Shared Function AplicarEstribosViga(frame As cFrame, pos As PosicionTramoViga,
                                                 estDto As RefuerzoEstribosVigaDTO,
                                                 opciones As RefuerzoImportOpciones, respetarRefMod As Boolean,
                                                 st As RefuerzoImportEstadisticas) As Integer
        Dim zona = frame.RefuerzoTransversal.FirstOrDefault(Function(z) z IsNot Nothing AndAlso z.Posicion = pos)
        Dim estaEnDefault = zona Is Nothing OrElse EsTransversalDefault(zona)
        Dim puedeEscribir = estaEnDefault OrElse (opciones.SobrescribirConValor AndAlso Not respetarRefMod)
        If Not puedeEscribir Then Return 0
        If zona Is Nothing Then
            zona = New cRefuerzoTransversalZona With {.Posicion = pos}
            frame.RefuerzoTransversal.Add(zona)
        End If
        Dim n As Integer = 0
        If estDto.NumEstribos.HasValue Then zona.NumEstribos = estDto.NumEstribos.Value : n += 1
        If Not String.IsNullOrWhiteSpace(estDto.Barra) Then
            Dim num As Integer
            If Integer.TryParse(estDto.Barra.Replace("#", "").Trim(), num) Then zona.NumeroBarra = num : n += 1
        End If
        If estDto.Ramas.HasValue Then zona.CantEstribos = estDto.Ramas.Value : n += 1
        If estDto.SeparacionM.HasValue Then zona.Separacion = estDto.SeparacionM.Value : n += 1
        If Not estaEnDefault AndAlso n > 0 Then st.CeldasSobrescritas += 1
        Return n
    End Function

    Private Shared Function EsTransversalDefault(z As cRefuerzoTransversalZona) As Boolean
        Return z.NumEstribos = 10 AndAlso z.NumeroBarra = 3 AndAlso z.CantEstribos = 2 AndAlso Math.Abs(z.Separacion - 0.1) < 0.0001
    End Function

    ' ── Columnas ─────────────────────────────────────────────────────────

    Private Shared Function AplicarAColumna(m As ColumnaMatchInfo, opciones As RefuerzoImportOpciones,
                                             editadaAMano As Boolean, st As RefuerzoImportEstadisticas) As Integer
        If m.Tramo Is Nothing Then Return 0
        Dim respetarRefMod = editadaAMano AndAlso Not opciones.SobrescribirRefModificado
        Dim n As Integer = 0

        ' Longitudinal Top/Bottom
        n += AplicarBarrasColumna(m.Tramo.Refuerzo_Col_Top, m.BarrasTop(opciones), opciones, respetarRefMod, st)
        n += AplicarBarrasColumna(m.Tramo.Refuerzo_Col_Bottom, m.BarrasBottom(opciones), opciones, respetarRefMod, st)

        ' Estribos
        Dim e = m.EstribosEfectivos(opciones)
        Dim ramas = m.RamasEfectivas(opciones)
        If e IsNot Nothing Then
            If Not String.IsNullOrWhiteSpace(e.Barra) AndAlso
               (String.IsNullOrWhiteSpace(m.Tramo.Numero_Barras_Estribo) OrElse opciones.SobrescribirConValor) Then
                If Not (respetarRefMod AndAlso Not String.IsNullOrWhiteSpace(m.Tramo.Numero_Barras_Estribo)) Then
                    m.Tramo.Numero_Barras_Estribo = e.Barra : n += 1
                End If
            End If
            n += EscribirSingle(Function() m.Tramo.Separacion_Estribos, Sub(v) m.Tramo.Separacion_Estribos = v, e.SepZonaConfinadaM, opciones, respetarRefMod, st)
            n += EscribirSingle(Function() m.Tramo.Separacion_Estribos_ZNC, Sub(v) m.Tramo.Separacion_Estribos_ZNC = v, e.SepZonaNoConfinadaM, opciones, respetarRefMod, st)
            n += EscribirInteger(Function() m.Tramo.Num_Estribos_ZC, Sub(v) m.Tramo.Num_Estribos_ZC = v, e.NumEstribosZC, opciones, respetarRefMod, st)

            ' Ramas con normalización B ≤ H (decisión Frank 2026-12-04):
            ' si el tramo tiene B_Plano > H_Plano, giramos: Largo ↔ Corto.
            If opciones.ImportarRamasColumnas AndAlso TieneRamas(ramas) Then
                Dim ramasLargo = ramas.RamasLargo.Value, ramasCorto = ramas.RamasCorto.Value
                If m.Tramo.B_Plano > 0 AndAlso m.Tramo.H_Plano > 0 AndAlso m.Tramo.B_Plano > m.Tramo.H_Plano Then
                    Dim tmp = ramasLargo : ramasLargo = ramasCorto : ramasCorto = tmp
                    m.RamasGiradas = True
                End If
                n += EscribirInteger(Function() m.Tramo.Num_Ramas_Largo, Sub(v) m.Tramo.Num_Ramas_Largo = v, ramasLargo, opciones, respetarRefMod, st)
                n += EscribirInteger(Function() m.Tramo.Num_Ramas_Corto, Sub(v) m.Tramo.Num_Ramas_Corto = v, ramasCorto, opciones, respetarRefMod, st)
            End If
        End If

        Return n
    End Function

    Private Shared Function AplicarBarrasColumna(destino As Tramo_Columna.Refuerzo_Longitudinal,
                                                  barras As Dictionary(Of String, Integer),
                                                  opciones As RefuerzoImportOpciones, respetarRefMod As Boolean,
                                                  st As RefuerzoImportEstadisticas) As Integer
        If destino Is Nothing OrElse Not TieneBarras(barras) Then Return 0
        st.CeldasNoImportables += barras.Keys.Where(Function(k) Not BarrasColumnaARCO.Contains(k)).Count()
        Dim importables = barras.Where(Function(kv) BarrasColumnaARCO.Contains(kv.Key)).ToList()
        If importables.Count = 0 Then Return 0

        ' El armado de un extremo es una unidad: se llena si está vacío o se REEMPLAZA completo.
        ' Escribir calibre por calibre mezclaba el armado viejo con el nuevo (16#8 + 12#6).
        If Not EstaVacio(destino) Then
            If respetarRefMod OrElse Not opciones.SobrescribirConValor Then Return 0
            For Each clave In BarrasColumnaARCO
                If GetBarraCol(destino, clave) <> 0 Then st.CeldasSobrescritas += 1
                SetBarraCol(destino, clave, 0)
            Next
        End If
        For Each kv In importables
            SetBarraCol(destino, kv.Key, kv.Value)
        Next
        Return importables.Count
    End Function

    Private Shared Function EstaVacio(r As Tramo_Columna.Refuerzo_Longitudinal) As Boolean
        Return r Is Nothing OrElse BarrasColumnaARCO.All(Function(clave) GetBarraCol(r, clave) = 0)
    End Function

    Private Shared Function GetBarraCol(r As Tramo_Columna.Refuerzo_Longitudinal, clave As String) As Integer
        Select Case clave
            Case "#2" : Return r.Barras_2
            Case "#3" : Return r.Barras_3
            Case "#4" : Return r.Barras_4
            Case "#5" : Return r.Barras_5
            Case "#6" : Return r.Barras_6
            Case "#7" : Return r.Barras_7
            Case "#8" : Return r.Barras_8
            Case "#10" : Return r.Barras_10
            Case Else : Return 0
        End Select
    End Function

    Private Shared Sub SetBarraCol(r As Tramo_Columna.Refuerzo_Longitudinal, clave As String, valor As Integer)
        Select Case clave
            Case "#2" : r.Barras_2 = valor
            Case "#3" : r.Barras_3 = valor
            Case "#4" : r.Barras_4 = valor
            Case "#5" : r.Barras_5 = valor
            Case "#6" : r.Barras_6 = valor
            Case "#7" : r.Barras_7 = valor
            Case "#8" : r.Barras_8 = valor
            Case "#10" : r.Barras_10 = valor
        End Select
    End Sub

    Private Shared Function EscribirSingle(leer As Func(Of Single), escribir As Action(Of Single),
                                            valor As Double?, opciones As RefuerzoImportOpciones,
                                            respetarRefMod As Boolean, st As RefuerzoImportEstadisticas) As Integer
        If Not valor.HasValue Then Return 0
        Dim actual = leer()
        Dim puedeEscribir = actual = 0 OrElse opciones.SobrescribirConValor
        If Not puedeEscribir Then Return 0
        If respetarRefMod AndAlso actual <> 0 Then Return 0
        If actual <> 0 Then st.CeldasSobrescritas += 1
        escribir(CSng(valor.Value))
        Return 1
    End Function

    Private Shared Function EscribirInteger(leer As Func(Of Integer), escribir As Action(Of Integer),
                                             valor As Integer?, opciones As RefuerzoImportOpciones,
                                             respetarRefMod As Boolean, st As RefuerzoImportEstadisticas) As Integer
        If Not valor.HasValue Then Return 0
        Dim actual = leer()
        Dim puedeEscribir = actual = 0 OrElse opciones.SobrescribirConValor
        If Not puedeEscribir Then Return 0
        If respetarRefMod AndAlso actual <> 0 Then Return 0
        If actual <> 0 Then st.CeldasSobrescritas += 1
        escribir(valor.Value)
        Return 1
    End Function

End Class

' ═════════════════════════════════════════════════════════════════════════
'  Resultado del emparejamiento + opciones + estadísticas
' ═════════════════════════════════════════════════════════════════════════

Public Enum AccionImport
    Importar
    Omitir
    Revisar
End Enum

''' <summary>Base común para la vista previa (vigas + columnas).</summary>
Public MustInherit Class MatchInfoBase
    Public Property Clave As String
    Public Property Accion As AccionImport = AccionImport.Importar
    Public Property Motivo As String
    ''' <summary>Cómo se emparejó este elemento: "Story|Label" (pass directo),
    ''' "Elevacion" (por cotas, cuando el JSON no trae ese piso) o "Vecino" (el plano no
    ''' trae el tramo y se completa con los de arriba y abajo). Vacío si no hay match.</summary>
    Public Property MatchTipo As String = ""
    Public MustOverride ReadOnly Property Dto_MatchQuality As String
    Public MustOverride ReadOnly Property Dto_Confianza As String
End Class

Public NotInheritable Class VigaMatchInfo
    Inherits MatchInfoBase
    Public Property Dto As RefuerzoVigaDTO
    Public Property Frame As cFrame
    ''' <summary>Viga padre que contiene al frame emparejado. Se usa para propagar el
    ''' rótulo del plano al NombrePlano de la viga (lo que la UI muestra en la lista).</summary>
    Public Property Viga As cViga
    Public Overrides ReadOnly Property Dto_MatchQuality As String
        Get
            Return If(Dto?.MatchQuality, "")
        End Get
    End Property
    Public Overrides ReadOnly Property Dto_Confianza As String
        Get
            Return If(Dto?.Confianza, "")
        End Get
    End Property
End Class

Public NotInheritable Class ColumnaMatchInfo
    Inherits MatchInfoBase
    Public Property Dto As RefuerzoColumnaDTO
    Public Property Columna As Columna
    Public Property Tramo As Tramo_Columna
    Public Property BarrasNoImportables As Boolean
    ''' <summary>True si al aplicar se normalizó B ≤ H intercambiando ramas largo/corto.</summary>
    Public Property RamasGiradas As Boolean

    ' Valores propuestos desde el tramo vecino para lo que el plano no dio (Nothing = no hace falta).
    Public Property CompletarTop As Dictionary(Of String, Integer)
    Public Property CompletarBottom As Dictionary(Of String, Integer)
    Public Property CompletarEstribos As RefuerzoEstribosColumnaDTO
    Public Property CompletarRamas As RefuerzoEstribosColumnaDTO
    ''' <summary>Qué se completó y de qué piso salió, para la vista previa y el informe.</summary>
    Public Property OrigenCompletado As String

    Public Function BarrasTop(op As RefuerzoImportOpciones) As Dictionary(Of String, Integer)
        Return If(op.CompletarConVecino AndAlso CompletarTop IsNot Nothing, CompletarTop, Dto?.Top?.Barras)
    End Function
    Public Function BarrasBottom(op As RefuerzoImportOpciones) As Dictionary(Of String, Integer)
        Return If(op.CompletarConVecino AndAlso CompletarBottom IsNot Nothing, CompletarBottom, Dto?.Bottom?.Barras)
    End Function
    Public Function EstribosEfectivos(op As RefuerzoImportOpciones) As RefuerzoEstribosColumnaDTO
        Return If(op.CompletarConVecino AndAlso CompletarEstribos IsNot Nothing, CompletarEstribos, Dto?.Estribos)
    End Function
    Public Function RamasEfectivas(op As RefuerzoImportOpciones) As RefuerzoEstribosColumnaDTO
        Return If(op.CompletarConVecino AndAlso CompletarRamas IsNot Nothing, CompletarRamas, Dto?.Estribos)
    End Function
    Public Overrides ReadOnly Property Dto_MatchQuality As String
        Get
            Return If(Dto?.MatchQuality, "")
        End Get
    End Property
    Public Overrides ReadOnly Property Dto_Confianza As String
        Get
            Return If(Dto?.Confianza, "")
        End Get
    End Property
End Class

Friend NotInheritable Class TramoColumnaRef
    Public Property Columna As Columna
    Public Property Tramo As Tramo_Columna
End Class

Friend NotInheritable Class FrameVigaRef
    Public Property Viga As cViga
    Public Property Frame As cFrame
End Class

''' <summary>Resultado de emparejar el JSON con el proyecto. Lo consume la UI
''' de vista previa y, al confirmar, se pasa a <see cref="RefuerzoImportService.Aplicar"/>.</summary>
Public NotInheritable Class RefuerzoImportResultado
    Public Property Dto As RefuerzoImportRootDTO
    Public Property Vigas As New List(Of VigaMatchInfo)
    Public Property Columnas As New List(Of ColumnaMatchInfo)
    Public Property VigasEnARCOSinJSON As New List(Of String)
    Public Property ColumnasEnARCOSinJSON As New List(Of String)
End Class

''' <summary>Opciones del diálogo de vista previa.</summary>
Public NotInheritable Class RefuerzoImportOpciones
    ''' <summary>True = sobrescribir celdas con valor; False = solo llenar vacías.</summary>
    Public Property SobrescribirConValor As Boolean = False
    ''' <summary>True = ignorar Ref_Modificado; False = respetar lo editado manualmente.</summary>
    Public Property SobrescribirRefModificado As Boolean = False
    ''' <summary>Incluir elementos con match_quality = por_coordenadas o parcial.</summary>
    Public Property IncluirPorCoordenadasYParcial As Boolean = False
    ''' <summary>Incluir elementos con confianza = baja.</summary>
    Public Property IncluirConfianzaBaja As Boolean = False
    ''' <summary>Importar las ramas de columna (default True, desmarcar si no se confía en el mapeo).</summary>
    Public Property ImportarRamasColumnas As Boolean = True
    ''' <summary>Columnas: completar barras, estribos o ramas que el plano no dio con el tramo vecino.</summary>
    Public Property CompletarConVecino As Boolean = True
End Class

Public NotInheritable Class RefuerzoImportEstadisticas
    Public Property VigasAplicadas As Integer
    Public Property ColumnasAplicadas As Integer
    Public Property ColumnasRecalculadas As Integer
    Public Property CeldasSobrescritas As Integer
    Public Property CeldasNoImportables As Integer
    ''' <summary>Tramos de columna que recibieron algún dato del tramo vecino.</summary>
    Public Property TramosCompletados As Integer
    ''' <summary>Tramos que siguen sin barras en Top o Bottom después de importar ("I2 · P01_(N+0.00)").</summary>
    Public Property TramosSinBarras As New List(Of String)
    ''' <summary>Aviso para el MessageBox final, vacío si todo corrió. Contiene razón por
    ''' la que no se recalculó DI/cortante (p. ej. faltan combinaciones de diseño).</summary>
    Public Property AvisoRecalculo As String = ""
End Class
