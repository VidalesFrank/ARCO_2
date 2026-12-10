Imports System.Runtime.Serialization

<Serializable>
Public Class cMuros

    ' ─────────────────────────────────────────────────────────────────────
    '  Enums de opciones de diseño (configurables por el usuario)
    ' ─────────────────────────────────────────────────────────────────────
    Public Enum eMetodoEB
        Deformaciones   ' solo C.21.9.6.2 (c > c_lim)
        Esfuerzos       ' solo C.21.9.6.3 (σ > 0.2·fc)
        Ambos           ' envolvente de los dos (default)
    End Enum

    Public Enum eChequeoC
        SoloSeccionCritica  ' norma pura: c solo en la base (default)
        AutomaticaEnvolvente ' sección con mayor Mu o Pu
        TodosPisos          ' conservador: c en cada sección
    End Enum

    Public Enum eFuenteC
        ETABS   ' usa C_I_Top/Bot/C_D_Top/Bot leídos de ETABS
        ARCO    ' usa C_*_ARCO calculados internamente (default)
    End Enum

    <OptionalField> Public Lista_Muros As New List(Of Muro)
    <OptionalField> Public Lista_Pisos_Muros As List(Of String)
    <OptionalField> Public Lista_fc_Muros As List(Of Single)

    <OptionalField> Public Lista_Combinaciones_Muros As New List(Of String)
    ' Lista legacy preservada por compatibilidad con proyectos antiguos.
    ' Nuevo código usa Lista_Combinaciones_ALR_G / _D.
    <OptionalField> Public Lista_Combinaciones_ALR_Muros As New List(Of String)
    ' Combinaciones de análisis: flexo-compresión, cortante, elementos de borde.
    ' Nombre heredado "Design"; representa el conjunto unificado.
    <OptionalField> Public ListA_Combinaciones_Design As New List(Of String)
    <OptionalField> Public ListA_Combinaciones_Sismo As New List(Of String)
    ' Deprecado — no se usa; queda para no romper deserialización de .esm viejos.
    <OptionalField> Public ListA_Combinaciones_EB As New List(Of String)
    ' Combinaciones específicas para ALR, separadas por tipo (NSR-10 muros 0.35).
    <OptionalField> Public Lista_Combinaciones_ALR_G As New List(Of String)
    <OptionalField> Public Lista_Combinaciones_ALR_D As New List(Of String)

    ' Combinaciones para c del chequeo por DEFORMACIONES (C.21.9.6.2), por
    ' dirección del muro: X → sismo X principal, Y → sismo Y principal.
    ' Subconjuntos de ListA_Combinaciones_Design. Mientras
    ' Combinaciones_C_Validadas = False, ARCO las propone solo a partir del
    ' nombre (MuroCombinacionesCService); al validarlas en
    ' Form_Muros_CombinacionesC quedan fijas. Cambiar las combinaciones de
    ' diseño vuelve a la propuesta automática.
    <OptionalField> Public Lista_Combinaciones_C_X As New List(Of String)
    <OptionalField> Public Lista_Combinaciones_C_Y As New List(Of String)
    <OptionalField> Public Combinaciones_C_Validadas As Boolean

    Public Info_Diseño As Boolean
    Public Info_Secciones As Boolean
    Public Info_Cortante As Boolean
    Public Info_Fuerzas As Boolean

    Public D_Techo_X As Single
    Public D_Techo_Y As Single

    '========= MACROPARAMETROS ========
    Public Factor_Forma As Single
    Public Densidad_X As Single
    Public Densidad_Y As Single
    Public IM_X As Single
    Public IM_Y As Single
    Public ArMean_X As Single
    Public ArMean_Y As Single

    ' Geometría propia del módulo — snapshot del import ETABS, independiente de otros módulos
    <OptionalField> Public Joints As New List(Of cJoint)()
    <OptionalField> Public Frames As New List(Of cFrame)()

    '========= OPCIONES DE DISEÑO (Form_Muros_Opciones) ========
    ' Todas <OptionalField> para compatibilidad con proyectos anteriores.
    ' OnDeserialized asigna los defaults NSR-10 si vienen en 0/Nothing.
    <OptionalField> Public Opt_Metodo_EB As eMetodoEB
    <OptionalField> Public Opt_Chequeo_C As eChequeoC
    <OptionalField> Public Opt_Aplicar_LwMu4Vu As Boolean
    ''' <summary>LV requerido = máx(Lw, Mu/4Vu) en vez de la suma de pisos que requieren EB, en pantalla y en todos los reportes.
    ''' Solo aplica con el método por deformaciones; leerla por LvReportePorDemanda.</summary>
    <OptionalField> Public Opt_LV_Reporte_Demanda As Boolean
    <OptionalField> Public Opt_Descontinuar_015fc As Boolean
    <OptionalField> Public Opt_Factor_CLim As Single
    <OptionalField> Public Opt_Fuente_C_Chequeo As eFuenteC
    <OptionalField> Public Opt_DuX_YaAmplificado As Boolean
    <OptionalField> Public Opt_DuY_YaAmplificado As Boolean
    <OptionalField> Public Opt_fy_Diseno As Single
    <OptionalField> Public Opt_Validado_Usuario As Boolean

    '========= CONDICIONES DEL PROYECTO (desde 2026-12-10) ========
    ' Límites de ALR (fracción de f'c·Ag) y criterio de muros protagónicos. Ajustables por proyecto;
    ' 0 = .esm anterior → AsegurarCondicionesProyecto pone los valores de la empresa.
    ''' <summary>ALR que decide el veredicto (35 %).</summary>
    <OptionalField> Public Opt_ALR_Limite As Single = MurosFichaService.ALR_LIMITE_DEF
    ''' <summary>ALR desde el que se avisa en los muros protagónicos (25 %).</summary>
    <OptionalField> Public Opt_ALR_Alerta As Single = MurosFichaService.ALR_ALERTA_DEF
    ''' <summary>ALR de referencia "moderado" (20 %).</summary>
    <OptionalField> Public Opt_ALR_Moderado As Single = MurosFichaService.ALR_MODERADO_DEF
    ''' <summary>%Vb acumulado mínimo, tope y relación de salto (fracciones) de la selección de protagónicos.</summary>
    <OptionalField> Public Opt_Prot_Minimo As Single = MurosMacroService.PROT_MINIMO_DEF
    <OptionalField> Public Opt_Prot_Maximo As Single = MurosMacroService.PROT_MAXIMO_DEF
    <OptionalField> Public Opt_Prot_Salto As Single = MurosMacroService.PROT_SALTO_DEF
    ''' <summary>Límite de deriva elástica (fracción; NSR-10 A.6.4.1 = 0.01) y fisurada sin el factor 0.7
    ''' (0 = automático: elástico / 0.7). Sustento: por qué se cambió; sale en el reporte.</summary>
    <OptionalField> Public Opt_Deriva_Limite As Single = CSng(MurosAlturaService.DERIVA_LIMITE)
    <OptionalField> Public Opt_Deriva_Limite_Fis As Single
    <OptionalField> Public Opt_Deriva_Sustento As String = ""
    ''' <summary>Perfil de derivas del Reporte Inicial: un modo del plugin (Tangente, Entrepiso, CentroMasa,
    ''' Verticales) o "Etabs" (tabla del proyecto). Vacío = automático, ver PerfilesDeriva.Elegido.</summary>
    <OptionalField> Public Opt_Deriva_Perfil As String = ""
    ''' <summary>Ajustes del ingeniero sobre la selección automática, por Muro.Name. Van aquí y no en
    ''' Muro para que sobrevivan a una reimportación.</summary>
    <OptionalField> Public Prot_Incluidos As New List(Of String)
    <OptionalField> Public Prot_Excluidos As New List(Of String)

    ''' <summary>Perfil de derivas revisado en el Informe de Estado (Nothing = leer de ETABS).</summary>
    <OptionalField> Public PerfilDerivasInforme As PerfilDerivasInforme

    ''' <summary>Checklists persistidos del Reporte Inicial de Muros (Nothing = usar defaults
    ''' de la UI, todos en "Pendiente"). Se emparejan por Detalle al cargar el diálogo.</summary>
    <OptionalField> Public ChecklistInfoRecibida As List(Of ItemChecklistInforme)
    <OptionalField> Public ChecklistDetallesAvance As List(Of ItemChecklistInforme)

    <OnDeserialized>
    Private Sub InicializarDefaults(ctx As StreamingContext)
        If Lista_Muros Is Nothing Then Lista_Muros = New List(Of Muro)
        If Lista_Pisos_Muros Is Nothing Then Lista_Pisos_Muros = New List(Of String)
        If Lista_fc_Muros Is Nothing Then Lista_fc_Muros = New List(Of Single)
        If Lista_Combinaciones_Muros Is Nothing Then Lista_Combinaciones_Muros = New List(Of String)
        If Lista_Combinaciones_ALR_Muros Is Nothing Then Lista_Combinaciones_ALR_Muros = New List(Of String)
        If ListA_Combinaciones_Design Is Nothing Then ListA_Combinaciones_Design = New List(Of String)
        If ListA_Combinaciones_Sismo Is Nothing Then ListA_Combinaciones_Sismo = New List(Of String)
        If ListA_Combinaciones_EB Is Nothing Then ListA_Combinaciones_EB = New List(Of String)
        If Lista_Combinaciones_ALR_G Is Nothing Then Lista_Combinaciones_ALR_G = New List(Of String)
        If Lista_Combinaciones_ALR_D Is Nothing Then Lista_Combinaciones_ALR_D = New List(Of String)
        If Lista_Combinaciones_C_X Is Nothing Then Lista_Combinaciones_C_X = New List(Of String)
        If Lista_Combinaciones_C_Y Is Nothing Then Lista_Combinaciones_C_Y = New List(Of String)
        If Joints Is Nothing Then Joints = New List(Of cJoint)()
        If Frames Is Nothing Then Frames = New List(Of cFrame)()
        AsegurarDefaultsOpciones()
        AsegurarCondicionesProyecto()
    End Sub

    ''' <summary>Completa con los valores de la empresa lo que venga en 0 o sin lista (.esm anteriores).</summary>
    Public Sub AsegurarCondicionesProyecto()
        If Opt_ALR_Limite <= 0 Then Opt_ALR_Limite = MurosFichaService.ALR_LIMITE_DEF
        If Opt_ALR_Alerta <= 0 Then Opt_ALR_Alerta = MurosFichaService.ALR_ALERTA_DEF
        If Opt_ALR_Moderado <= 0 Then Opt_ALR_Moderado = MurosFichaService.ALR_MODERADO_DEF
        If Opt_Prot_Minimo <= 0 Then Opt_Prot_Minimo = MurosMacroService.PROT_MINIMO_DEF
        If Opt_Prot_Maximo <= 0 Then Opt_Prot_Maximo = MurosMacroService.PROT_MAXIMO_DEF
        If Opt_Prot_Salto <= 0 Then Opt_Prot_Salto = MurosMacroService.PROT_SALTO_DEF
        If Opt_Deriva_Limite <= 0 Then Opt_Deriva_Limite = CSng(MurosAlturaService.DERIVA_LIMITE)
        If Opt_Deriva_Sustento Is Nothing Then Opt_Deriva_Sustento = ""
        If Opt_Deriva_Perfil Is Nothing Then Opt_Deriva_Perfil = ""
        If Prot_Incluidos Is Nothing Then Prot_Incluidos = New List(Of String)
        If Prot_Excluidos Is Nothing Then Prot_Excluidos = New List(Of String)
    End Sub

    Public Sub AsegurarDefaultsOpciones()
        ' Si el proyecto es viejo, los enums entran como 0 (primer valor).
        ' Eso coincide con los defaults sugeridos (Deformaciones, SoloSeccionCritica, ETABS=0 pero queremos ARCO).
        ' Para evitar ambigüedad usamos la bandera Opt_Validado_Usuario: si es False, forzamos defaults NSR-10.
        If Not Opt_Validado_Usuario Then
            Opt_Metodo_EB = eMetodoEB.Ambos
            Opt_Chequeo_C = eChequeoC.SoloSeccionCritica
            Opt_Aplicar_LwMu4Vu = True
            Opt_Descontinuar_015fc = True
            Opt_Factor_CLim = 0.9F
            Opt_Fuente_C_Chequeo = eFuenteC.ARCO
            Opt_DuX_YaAmplificado = False
            Opt_DuY_YaAmplificado = False
            Opt_LV_Reporte_Demanda = False
            If Opt_fy_Diseno <= 0 Then Opt_fy_Diseno = 420.0F
        End If
    End Sub

    ''' <summary>¿Se reporta el LV requerido por demanda (Mu/4Vu)? Exige método por deformaciones.</summary>
    Public Function LvReportePorDemanda() As Boolean
        Return Opt_LV_Reporte_Demanda AndAlso Opt_Metodo_EB = eMetodoEB.Deformaciones
    End Function

    ' Combinaciones para c de los muros en la dirección dada. Sin validar, la
    ' propuesta automática; validadas, la lista del usuario. En ambos casos
    ' solo las que siguen siendo de diseño.
    Public Function CombinacionesC(direccion As eNumeradores.eDireccion) As List(Of String)
        Dim diseno = If(ListA_Combinaciones_Design, New List(Of String)())
        If Not Combinaciones_C_Validadas Then
            Return MuroCombinacionesCService.ProponerCombinacionesC(diseno, direccion)
        End If
        Dim lista = If(direccion = eNumeradores.eDireccion.Y, Lista_Combinaciones_C_Y, Lista_Combinaciones_C_X)
        If lista Is Nothing Then Return New List(Of String)()
        Dim setDiseno As New HashSet(Of String)(diseno)
        Return lista.Where(Function(c) setDiseno.Contains(c)).ToList()
    End Function

    ' Vuelve a la propuesta automática (al cambiar las combinaciones de diseño).
    Public Sub ReiniciarCombinacionesC()
        Combinaciones_C_Validadas = False
        If Lista_Combinaciones_C_X Is Nothing Then Lista_Combinaciones_C_X = New List(Of String)
        If Lista_Combinaciones_C_Y Is Nothing Then Lista_Combinaciones_C_Y = New List(Of String)
        Lista_Combinaciones_C_X.Clear()
        Lista_Combinaciones_C_Y.Clear()
    End Sub

End Class
