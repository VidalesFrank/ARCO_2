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

        ' ── Segunda pasada por ELEVACIÓN para columnas sin match (ARCO parte un
        '    elemento del plano en varios subniveles). Toma los tramos ARCO que
        '    no salieron en el primer pass y busca entries del JSON con MISMO
        '    label cuyo tramo_plano [nivel_inf_m, nivel_sup_m] contenga la
        '    elevación [Zi, Zf] del tramo ARCO. Marca MatchTipo = "Elevacion"
        '    para que el preview los resalte y el ingeniero confirme.
        EmparejarColumnasPorElevacion(r, tramosPorClave, dto.Columnas)

        Return r
    End Function

    Private Const TOLERANCIA_ELEVACION As Double = 0.01   ' 1 cm: cotas del plano suelen venir redondeadas

    Private Shared Sub EmparejarColumnasPorElevacion(r As RefuerzoImportResultado,
                                                      tramosPorClave As Dictionary(Of String, TramoColumnaRef),
                                                      jsonColumnas As List(Of RefuerzoColumnaDTO))
        If jsonColumnas Is Nothing OrElse r.ColumnasEnARCOSinJSON.Count = 0 Then Return
        ' Marcar MatchTipo = "Story|Label" a las que SI matchearon en el primer pass,
        ' para que la UI pueda distinguir las nuevas.
        For Each c In r.Columnas
            If String.IsNullOrEmpty(c.MatchTipo) AndAlso c.Tramo IsNot Nothing Then c.MatchTipo = "Story|Label"
        Next

        ' Agrupamos JSON por label (sin Story) para búsqueda rápida.
        Dim porLabel = New Dictionary(Of String, List(Of RefuerzoColumnaDTO))(StringComparer.OrdinalIgnoreCase)
        For Each cj In jsonColumnas
            Dim lbl = If(cj?.Label, "").Trim()
            If lbl = "" Then Continue For
            Dim lista As List(Of RefuerzoColumnaDTO) = Nothing
            If Not porLabel.TryGetValue(lbl, lista) Then
                lista = New List(Of RefuerzoColumnaDTO)
                porLabel(lbl) = lista
            End If
            lista.Add(cj)
        Next

        Dim claves = r.ColumnasEnARCOSinJSON.ToList()
        Dim rescatadas As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each clave In claves
            Dim par As TramoColumnaRef = Nothing
            If Not tramosPorClave.TryGetValue(clave, par) OrElse par?.Tramo Is Nothing Then Continue For
            Dim coord = par.Tramo.Coordenadas
            If coord Is Nothing Then Continue For
            Dim zMin = CDbl(Math.Min(coord.Zi, coord.Zf))
            Dim zMax = CDbl(Math.Max(coord.Zi, coord.Zf))
            If zMin = 0 AndAlso zMax = 0 Then Continue For   ' sin Z útil

            Dim partes = clave.Split("|"c)
            Dim label = If(partes.Length >= 2, partes(1), "")
            If label = "" Then Continue For
            Dim pool As List(Of RefuerzoColumnaDTO) = Nothing
            If Not porLabel.TryGetValue(label, pool) Then Continue For

            Dim candidatos = pool.Where(Function(cj) CubreElevacion(cj, zMin, zMax)).ToList()
            If candidatos.Count = 0 Then Continue For

            Dim info As New ColumnaMatchInfo With {.Dto = candidatos(0), .Clave = clave,
                                                    .Columna = par.Columna, .Tramo = par.Tramo,
                                                    .MatchTipo = "Elevacion"}
            If TieneBarraNoImportable(info.Dto?.Top?.Barras) OrElse TieneBarraNoImportable(info.Dto?.Bottom?.Barras) Then
                info.BarrasNoImportables = True
            End If
            If candidatos.Count = 1 Then
                info.Accion = AccionImport.Importar
            Else
                info.Accion = AccionImport.Revisar
                info.Motivo = $"ambigüedad por elevación: {candidatos.Count} tramos del plano cubren este subnivel"
            End If
            r.Columnas.Add(info)
            rescatadas.Add(clave)
        Next

        ' Retirar de "sin JSON" las que ya se emparejaron por elevación.
        If rescatadas.Count > 0 Then
            Dim restantes = r.ColumnasEnARCOSinJSON.Where(Function(k) Not rescatadas.Contains(k)).ToList()
            r.ColumnasEnARCOSinJSON.Clear()
            r.ColumnasEnARCOSinJSON.AddRange(restantes)
        End If
    End Sub

    ''' <summary>True si cualquiera de los tramos del plano (top/bottom) contiene el
    ''' rango [zMin, zMax] del tramo ARCO, con tolerancia TOLERANCIA_ELEVACION.</summary>
    Private Shared Function CubreElevacion(cj As RefuerzoColumnaDTO, zMin As Double, zMax As Double) As Boolean
        If cj Is Nothing Then Return False
        If Cubre(cj.Top?.TramoPlano, zMin, zMax) Then Return True
        If Cubre(cj.Bottom?.TramoPlano, zMin, zMax) Then Return True
        Return False
    End Function

    Private Shared Function Cubre(tp As RefuerzoTramoPlanoColumnaDTO, zMin As Double, zMax As Double) As Boolean
        If tp Is Nothing OrElse Not tp.NivelInfM.HasValue OrElse Not tp.NivelSupM.HasValue Then Return False
        Dim inf = Math.Min(tp.NivelInfM.Value, tp.NivelSupM.Value)
        Dim sup = Math.Max(tp.NivelInfM.Value, tp.NivelSupM.Value)
        Return (zMin >= inf - TOLERANCIA_ELEVACION) AndAlso (zMax <= sup + TOLERANCIA_ELEVACION)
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
        For Each m In resultado.Columnas
            If Not DebeAplicar(m, opciones) Then Continue For
            Dim n = AplicarAColumna(m, opciones, st)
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
            End If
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
        If m.Accion <> AccionImport.Importar Then Return False
        Dim mq = If(m.Dto_MatchQuality, "").ToLowerInvariant()
        Dim conf = If(m.Dto_Confianza, "").ToLowerInvariant()
        If (mq = "por_coordenadas" OrElse mq = "parcial") AndAlso Not opciones.IncluirPorCoordenadasYParcial Then Return False
        If conf = "baja" AndAlso Not opciones.IncluirConfianzaBaja Then Return False
        Return True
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
                                             st As RefuerzoImportEstadisticas) As Integer
        If m.Tramo Is Nothing Then Return 0
        Dim respetarRefMod = m.Columna.Ref_Modificado AndAlso Not opciones.SobrescribirRefModificado
        Dim n As Integer = 0

        ' Longitudinal Top/Bottom
        If m.Dto?.Top IsNot Nothing Then n += AplicarBarrasColumna(m.Tramo.Refuerzo_Col_Top, m.Dto.Top.Barras, opciones, respetarRefMod, st)
        If m.Dto?.Bottom IsNot Nothing Then n += AplicarBarrasColumna(m.Tramo.Refuerzo_Col_Bottom, m.Dto.Bottom.Barras, opciones, respetarRefMod, st)

        ' Estribos
        Dim e = m.Dto?.Estribos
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
            If opciones.ImportarRamasColumnas AndAlso e.RamasLargo.HasValue AndAlso e.RamasCorto.HasValue Then
                Dim ramasLargo = e.RamasLargo.Value, ramasCorto = e.RamasCorto.Value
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
        If destino Is Nothing OrElse barras Is Nothing OrElse barras.Count = 0 Then Return 0
        Dim n As Integer = 0
        Dim destinoEstabaVacio = (destino.Barras_2 = 0 AndAlso destino.Barras_3 = 0 AndAlso destino.Barras_4 = 0 _
                                  AndAlso destino.Barras_5 = 0 AndAlso destino.Barras_6 = 0 AndAlso destino.Barras_7 = 0 _
                                  AndAlso destino.Barras_8 = 0 AndAlso destino.Barras_10 = 0)
        For Each kv In barras
            If Not BarrasColumnaARCO.Contains(kv.Key) Then
                st.CeldasNoImportables += 1
                Continue For
            End If
            Dim actual = GetBarraCol(destino, kv.Key)
            Dim puedeEscribir = actual = 0 OrElse destinoEstabaVacio
            If Not puedeEscribir Then
                If respetarRefMod Then Continue For
                If Not opciones.SobrescribirConValor Then Continue For
                st.CeldasSobrescritas += 1
            End If
            SetBarraCol(destino, kv.Key, kv.Value)
            n += 1
        Next
        Return n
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
    ''' <summary>Cómo se emparejó este elemento: "Story|Label" (pass directo) o
    ''' "Elevacion" (segunda pasada, el elemento del plano cubre varios subniveles
    ''' que ARCO tiene como tramos separados). Vacío si no hay match.</summary>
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
End Class

Public NotInheritable Class RefuerzoImportEstadisticas
    Public Property VigasAplicadas As Integer
    Public Property ColumnasAplicadas As Integer
    Public Property ColumnasRecalculadas As Integer
    Public Property CeldasSobrescritas As Integer
    Public Property CeldasNoImportables As Integer
    ''' <summary>Aviso para el MessageBox final, vacío si todo corrió. Contiene razón por
    ''' la que no se recalculó DI/cortante (p. ej. faltan combinaciones de diseño).</summary>
    Public Property AvisoRecalculo As String = ""
End Class
