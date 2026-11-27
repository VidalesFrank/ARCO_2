Imports System.Runtime.Serialization

<Serializable>
Public Class SeccionMuro

    Public Name As String
    Public Piso As String
    Public Altura As Single
    Public Seccion As String
    Public Coordenadas As cCoordenadasElemento

    '------------ INFORMACION GENERAL DE LA SECCION ----------------
    Public fc As Single
    Public fy As Single
    Public Lw_Model As Single
    Public tw_Model As Single
    Public Direccion_Muro As eNumeradores.eDireccion
    Public Lw_Planos As Single
    Public tw_Planos As Single
    Public H_Libre As Single
    Public H As Single
    Public Coor_Z_Top As Single
    Public Coor_Z_Bot As Single

    Public AgM As Single

    Public S_Patron As Boolean
    Public S_Similar As String

    '--------------- VERIFICACIONES INICIALES ---------------
    Public V_Limite_Cuantia As Single

    '---------------------------- FLEXO-COMPRESION -----------------------------
    '----------- INFORMACION DE ENTRADA (REQUERIDA) ------------
    Public Malla As New Malla_Patron
    Public As_Top_Req As Single
    Public As_Bot_Req As Single
    Public Cuantia_Top_Req As Single
    Public Cuantia_Bot_Req As Single

    '----------- INFORMACION DE LEIDA (COLOCADA) ------------
    Public Refuerzo_Muro_Top As New Refuerzo_Longitudinal

    <OptionalField> Public Refuerzo_Muro_Top_Pr As New Refuerzo_Longitudinal_Prueba

    Public Cuantia_Top_Col As Single
    Public AsT_Top_Col As Single
    Public Cantidad_Barras_Col_Top As Integer

    Public Refuerzo_Muro_Bottom As New Refuerzo_Longitudinal

    <OptionalField> Public Refuerzo_Muro_Bot_Pr As New Refuerzo_Longitudinal_Prueba

    Public Cuantia_Bot_Col As Single
    Public AsT_Bot_Col As Single
    Public Cantidad_Barras_Col_Bot As Integer

    '-------- VERIFICACION DE CAPACIDAD FLEXO-COMPRESION -----------
    Public Rho_Min_L As Single
    Public F_Flexo_Top As Single
    Public F_Flexo_Bot As Single

    '-------------------------- CORTANTE --------------------------
    '----------- INFORMACION DE ENTRADA (REQUERIDA) ------------
    Public AsH_Req_Top As Single
    Public AsH_Req_Bot As Single

    ' ------------ INFORMACION LEIDA DE PLANOS ----------------
    Public RefH_W_Col As New Refuerzo_Patron
    Public AsH_Col As Single
    Public Rho_H_col As Single

    '--------------- VERIFICACION DE LA CAPACIDAD A CORTANTE ---------------
    Public Rho_Min_T As Single
    Public F_Cortante As Single
    Public Vu As Single
    Public Vc As Single
    Public Vs As Single
    Public Vn As Single

    '--------------- ELEMENTOS DE BORDE ---------------
    '----------------- VERIFICACION DE EB POR ESFUERZO ---------------
    Public Esf_Lim As Single
    Public Esf_max As Single

    Public Esf_I_Top As Single
    Public Esf_I_Bot As Single
    Public Chequeo_EB_I_Top_Esf As String
    Public Chequeo_EB_I_Bot_Esf As String

    Public Esf_D_Top As Single
    Public Esf_D_Bot As Single
    Public Chequeo_EB_D_Top_Esf As String
    Public Chequeo_EB_D_Bot_Esf As String

    Public Req_EB_I_Top_Esp As Boolean
    Public Req_EB_I_Top_NoEsp As Boolean
    Public Req_EB_I_Bot_Esp As Boolean
    Public Req_EB_I_Bot_NoEsp As Boolean

    Public Req_EB_D_Top_Esp As Boolean
    Public Req_EB_D_Top_NoEsp As Boolean
    Public Req_EB_D_Bot_Esp As Boolean
    Public Req_EB_D_Bot_NoEsp As Boolean

    '----------------- VERIFICACION DE EB POR DEFORMACIONES ---------------
    Public C_Limite As Single

    '------------ PROFUNDIDAD DE EJE NEUTRO LEIDA DEL ETABS -------------
    Public C_I_Top As Single
    Public C_I_Bot As Single
    Public C_D_Top As Single
    Public C_D_Bot As Single

    '------------ PROFUNDIDAD DE EJE NEUTRO CALCULADA POR ARCO -------------
    ' Se calcula en VerificarMuro recorriendo las combinaciones de diseño con
    ' AnalisisSeccionV2Service.CalcularEjeNeutroDadoP sobre la sección Top/Bot.
    ' Guardamos el máximo c para cada borde (I = fibra extrema izquierda bajo M+;
    ' D = fibra extrema derecha bajo M-).
    <OptionalField> Public C_I_Top_ARCO As Single
    <OptionalField> Public C_I_Bot_ARCO As Single
    <OptionalField> Public C_D_Top_ARCO As Single
    <OptionalField> Public C_D_Bot_ARCO As Single

    '------------ ESFUERZOS CALCULADOS POR ARCO -------------
    ' σ = Pu/(Lw·tw) + 6·Mu/(tw·Lw²)  [MPa] — máximo entre todas las combinaciones
    ' de análisis. El mismo σ se asigna a I y D porque el muro es simétrico.
    <OptionalField> Public Esf_I_Top_ARCO As Single
    <OptionalField> Public Esf_I_Bot_ARCO As Single
    <OptionalField> Public Esf_D_Top_ARCO As Single
    <OptionalField> Public Esf_D_Bot_ARCO As Single
    <OptionalField> Public Combo_Esf_Top As String
    <OptionalField> Public Combo_Esf_Bot As String

    <OptionalField> Public Combo_C_I_Top As String
    <OptionalField> Public Combo_C_I_Bot As String
    <OptionalField> Public Combo_C_D_Top As String
    <OptionalField> Public Combo_C_D_Bot As String

    ' Pu/Mu/Vu asociados a la combinación que gobernó c (para mínimo max(Lw, Mu/4Vu))
    <OptionalField> Public Pu_Gob_Top As Single
    <OptionalField> Public Mu_Gob_Top As Single
    <OptionalField> Public Vu_Gob_Top As Single
    <OptionalField> Public Pu_Gob_Bot As Single
    <OptionalField> Public Mu_Gob_Bot As Single
    <OptionalField> Public Vu_Gob_Bot As Single

    Public Chequeo_EB_I_Top_Def As String
    Public Chequeo_EB_I_Bot_Def As String
    Public Chequeo_EB_D_Top_Def As String
    Public Chequeo_EB_D_Bot_Def As String

    '------------ CREACION DE LOS EB -------------
    Public EB_I_Top As New ElementoBorde
    Public EB_I_Bot As New ElementoBorde
    Public EB_D_Top As New ElementoBorde
    Public EB_D_Bot As New ElementoBorde

    Public Lista_ALR As New List(Of ALR)
    Public Lista_Combinaciones As New List(Of Fuerzas_Elementos)

    Public ListaRefuerzos_Bot As New List(Of Refuerzo)
    Public ListaRefuerzoCompleto_Bot As New List(Of RefuerzoSimple)
    Public ListaRefuerzos_Top As New List(Of Refuerzo)
    Public ListaRefuerzoCompleto_Top As New List(Of RefuerzoSimple)


    '-------- DIAGRAMA DE INTERACCIÓN ------
    <OptionalField> Public Lista_Mn_Top As List(Of Single)
    <OptionalField> Public Lista_Pn_Top As List(Of Single)
    <OptionalField> Public Lista_M_Top As List(Of Single)
    <OptionalField> Public Lista_P_Top As List(Of Single)

    <OptionalField> Public Lista_Mn_Bot As List(Of Single)
    <OptionalField> Public Lista_Pn_Bot As List(Of Single)
    <OptionalField> Public Lista_M_Bot As List(Of Single)
    <OptionalField> Public Lista_P_Bot As List(Of Single)

    Public Factor_Demanda_Flexo_Top As Single
    <OptionalField> Public Combinacion_Demanda_Flexo_Top As String
    Public Factor_Demanda_Flexo_Bot As Single
    <OptionalField> Public Combinacion_Demanda_Flexo_Bot As String

    <OnDeserializing>
    Private Sub InicializarDefaults(ctx As StreamingContext)
        Lista_ALR = New List(Of ALR)
        Lista_Combinaciones = New List(Of Fuerzas_Elementos)
        ListaRefuerzos_Bot = New List(Of Refuerzo)
        ListaRefuerzoCompleto_Bot = New List(Of RefuerzoSimple)
        ListaRefuerzos_Top = New List(Of Refuerzo)
        ListaRefuerzoCompleto_Top = New List(Of RefuerzoSimple)
        Refuerzo_Muro_Top_Pr = New Refuerzo_Longitudinal_Prueba()
        Refuerzo_Muro_Bot_Pr = New Refuerzo_Longitudinal_Prueba()
        Lista_Mn_Top = New List(Of Single)
        Lista_Pn_Top = New List(Of Single)
        Lista_M_Top = New List(Of Single)
        Lista_P_Top = New List(Of Single)
        Lista_Mn_Bot = New List(Of Single)
        Lista_Pn_Bot = New List(Of Single)
        Lista_M_Bot = New List(Of Single)
        Lista_P_Bot = New List(Of Single)
    End Sub

    <Serializable>
    Public Class ElementoBorde

        Public Tipo_EB_Col As String
        Public Tipo_EB_Req As String
        Public L_EB As Single
        Public L_EB_Req As Single
        Public Barras_L As New Refuerzo_Longitudinal
        Public Cuantia_L As Single
        Public Ash As Single
        Public Ash_Req As Single

        Public RefH As New Refuerzo_Patron
        Public RefH_Req As Single

    End Class

    <Serializable>
    Public Class Refuerzo_Longitudinal

        Public Barras_2 As Integer
        Public Barras_3 As Integer
        Public Barras_4 As Integer
        Public Barras_5 As Integer
        Public Barras_6 As Integer
        Public Barras_7 As Integer
        Public Barras_8 As Integer
        Public Barras_10 As Integer

    End Class

    <Serializable>
    Public Class Refuerzo_Patron

        Public Acero As String
        Public Capas As Integer
        Public Separacion As Single
        Public Acero_T As Single

    End Class

    <Serializable>
    Public Class Malla_Patron

        Public Tipo_Malla As eNumeradores.MallaTipo
        Public Malla As String
        Public Capas As Integer
        Public Acero_T As Single

    End Class

    <Serializable>
    Public Class Fuerzas_Elementos

        Public Name As String
        ' Legacy: valores absolutos máximos entre Top y Bot (compat código existente).
        Public P As Single
        Public V2 As Single
        Public V3 As Single
        Public T As Single
        Public M2 As Single
        Public M3 As Single

        ' Con signo: separados Top/Bot, necesarios para evaluar σ_I vs σ_D
        ' del instante crítico. P_Top/P_Bot: compresión positiva y tracción
        ' NEGATIVA (P de ETABS invertido) si P_ConSigno = True; en proyectos
        ' anteriores al 2026-11-27 son |P| y la tracción figura como compresión.
        ' M3 y V2 preservan el signo real para decidir qué borde comprime.
        ' Convención: M3 > 0 comprime el borde Derecho (D);
        '             M3 < 0 comprime el borde Izquierdo (I).
        <OptionalField> Public P_Top As Single
        <OptionalField> Public M3_Top As Single
        <OptionalField> Public V2_Top As Single
        <OptionalField> Public P_Bot As Single
        <OptionalField> Public M3_Bot As Single
        <OptionalField> Public V2_Bot As Single
        ' True si la importación pobló los campos *_Top/*_Bot con signo.
        ' En .esm viejos queda False por default (OptionalField), y los consumidores
        ' caen al comportamiento legacy (P, M3, V2 absolutos para ambas secciones).
        <OptionalField> Public TieneFuerzasConSigno As Boolean
        ' True si P_Top/P_Bot conservan el signo (tracción < 0). False en .esm
        ' viejos: hay que reimportar Pier Forces para que la tracción cuente.
        <OptionalField> Public P_ConSigno As Boolean

    End Class

    <Serializable>
    Public Class ALR

        Public Combinacion As String
        Public ALR As Single

    End Class

    <Serializable>
    Public Class BarraInfo
        Public Property Id As Integer
        Public Property Id_Barra As Integer
        Public Property String_Barra As String
        Public Property Count_Barras As Integer
        Public Property Ast As Single
        Public Property Db As Single
        Public Property Separacion As Single
    End Class

    <Serializable>
    Public Class Refuerzo_Longitudinal_Prueba
        Public Property Barras As New List(Of BarraInfo)

        <OnDeserializing>
        Private Sub InicializarDefaults(ctx As StreamingContext)
            Barras = New List(Of BarraInfo)
        End Sub

        Public Sub OrdenarBarrasPorId()
            Barras = Barras.OrderByDescending(Function(b) b.Id_Barra).ToList()
        End Sub

    End Class

    <Serializable>
    Public Class cCoordenadasElemento
        Public Property Xi As Single
        Public Property Yi As Single
        Public Property Zi As Single

        Public Property Xf As Single
        Public Property Yf As Single
        Public Property Zf As Single
    End Class

End Class
