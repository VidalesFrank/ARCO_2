Imports ARCO.Funciones_00_Varias
Imports ARCO.Funciones_04_Escalera

''' <summary>
''' Cálculo del módulo Escaleras, sacado de Form_04_Escaleras.Button2_Click
''' (2026-11-28). Traslado mecánico: mismas expresiones y mismos tipos (Single);
''' los valores de entrada salen de Proyecto_Escaleras en vez de las variables
''' locales del handler. El formulario conserva la lectura de los TextBox, la
''' selección de combos (sus eventos recalculan separaciones) y el llenado.
''' Equivalencia verificada contra el ejecutable anterior (mismos campos de
''' salida, bit a bit) y en EscaleraServiceTests.
''' </summary>
Public Class EscaleraService

    ''' <summary>
    ''' Cargas mayoradas del tramo inclinado y del descanso (guarda Wu_Inclinada y
    ''' Wu_Descanso) y devuelve las de servicio para la deflexión.
    ''' </summary>
    Public Shared Function CalcularCargas(p As Proyecto_Escaleras) As (WservInclinada As Single, WservDescanso As Single)
        Dim Peso_Losa As Single = p.h * p.P_ConR * p.A_Estudio
        Dim Peso_Impuesta As Single = p.C_Imp * p.A_Estudio
        Dim Peso_Viva As Single = p.C_Viv * p.A_Estudio
        Dim Peso_ImpuestaPeldanos As Single = p.C_Imp * p.A_Estudio * (p.Huella + p.Contrahuella) / p.Huella

        Dim Wpp_Inclinada As Single = (Peso_Losa / (Math.Cos(Math.Atan(p.Contrahuella / p.Huella)))) + Peso_ImpuestaPeldanos
        p.Wu_Inclinada = 1.2 * Wpp_Inclinada + 1.6 * Peso_Viva
        p.Wu_Descanso = 1.2 * Peso_Losa + 1.2 * Peso_Impuesta + 1.6 * Peso_Viva

        ' Cargas de servicio para deflexión (sin factores de amplificación)
        Return (Wpp_Inclinada + Peso_Viva, Peso_Losa + Peso_Impuesta + Peso_Viva)
    End Function

    ''' <summary>Diagramas M y V en nPuntos + 1 tramos a lo largo de L_Total.</summary>
    Public Shared Sub CalcularDiagramas(p As Proyecto_Escaleras, nPuntos As Integer)
        p.Abscisas.Clear()
        p.Momentos.Clear()
        p.Cortantes.Clear()
        Dim N_Puntos As Integer = nPuntos + 1
        For i = 0 To p.L_Total Step p.L_Total / N_Puntos
            p.Abscisas.Add(i)
            p.Momentos.Add(MomentoEscalera(i, p.L_Peldanos, p.L_Descanso, p.Wu_Inclinada, p.Wu_Descanso))
            p.Cortantes.Add(CortanteEscalera(i, p.L_Peldanos, p.L_Descanso, p.Wu_Inclinada, p.Wu_Descanso))
        Next
    End Sub

    ''' <summary>As de temperatura con la cuantía que da el usuario (EvaluarDobleRefuerzo la redefine).</summary>
    Public Shared Sub CalcularTemperatura(p As Proyecto_Escaleras, cuantia As Single)
        p.Cuantia_Temperatura = cuantia
        p.Acero_Temperatura = p.h * p.A_Estudio * p.Cuantia_Temperatura * 1000 ^ 2
    End Sub

    ''' <summary>Flexión inferior con el momento máximo del diagrama.</summary>
    Public Shared Sub CalcularFlexion(p As Proyecto_Escaleras)
        p.Mu = Math.Round(p.Momentos.Max, 2)
        p.Acero_Flexion = DiseñoFlexion(p.fy, p.fc, p.A_Estudio * 1000, p.h * 1000, p.Recubrimiento * 1000, p.Mu, 1.4 / p.fy, 0.0033)
        p.Cuantia_Flexion = Math.Round(p.Acero_Flexion / (p.A_Estudio * (p.h - p.Recubrimiento) * 1000000), 5)
    End Sub

    ''' <summary>Vu del diagrama y φVc = 0.75·0.17·√f'c·b·d.</summary>
    Public Shared Sub CalcularCortante(p As Proyecto_Escaleras)
        p.Vu = Math.Max(p.Cortantes.Max, Math.Abs(p.Cortantes.Min))
        p.Vc = 0.75 * 0.17 * Math.Sqrt(p.fc) * 1000 * (p.h - p.Recubrimiento) * p.A_Estudio
    End Sub

    ''' <summary>Deflexión inmediata (Ie de Branson) y de largo plazo (λ = 2).</summary>
    Public Shared Sub CalcularDeflexiones(p As Proyecto_Escaleras, Wserv1 As Single, Wserv2 As Single)
        Dim fc As Single = p.fc, h As Single = p.h, rec As Single = p.Recubrimiento
        Dim b As Single = p.A_Estudio, L1 As Single = p.L_Peldanos, L2 As Single = p.L_Descanso, L As Single = p.L_Total

        ' Ec en MPa → kN/m² (1 MPa = 1000 kN/m²) para usar con L en m y w en kN/m
        Dim Ec_MPa As Single = 4700.0F * Math.Sqrt(fc)
        Dim Ec_kNm2 As Single = Ec_MPa * 1000.0F
        p.Ec = Ec_MPa

        Dim d As Single = h - rec   ' peralte efectivo (m)

        ' Inercia bruta por ancho b (m^4)
        Dim Ig As Single = CalcularIg(b, h)
        p.Ig = Ig

        ' fr = 0.62·√fc (MPa) → Mcr = fr·Ig/yt en kN·m (fr en kN/m², yt = h/2)
        Dim fr_MPa As Single = 0.62F * Math.Sqrt(fc)
        Dim fr_kNm2 As Single = fr_MPa * 1000.0F
        p.fr = fr_MPa
        Dim yt As Single = h / 2.0F
        Dim Mcr As Single = fr_kNm2 * Ig / yt    ' kN·m
        p.Mcr = Mcr

        ' As en m² (el calculado para la sección de estudio)
        Dim As_m2 As Single = p.Acero_Flexion / 1.0E6F
        Dim n As Single = 200000.0F / Ec_MPa  ' n = Es/Ec
        Dim Icr As Single = CalcularIcr(b, d, As_m2, n)
        p.Icr = Icr

        Dim Ma As Single = p.Mu   ' momento máximo de diseño (kN·m)
        Dim Ie As Single = CalcularIe(Mcr, Ma, Ig, Icr)
        p.Ie = Ie

        ' Carga de servicio equivalente (kN/m) para el tramo total L
        Dim Weq As Single = CargaEquivalente(Wserv1, L1, Wserv2, L2)
        p.W_Equivalente = Weq

        Dim delta_m As Single = CalcularDeflexion(Weq, L, Ec_kNm2, Ie)
        p.Delta_Inmediata = delta_m * 1000.0F   ' mm

        ' Admisible L/360 para deflexión inmediata
        p.Delta_Adm_360 = (L / 360.0F) * 1000.0F  ' mm
        p.Verif_Deflexion_360 = (p.Delta_Inmediata <= p.Delta_Adm_360)

        ' Largo plazo: λ = 2.0 (sin refuerzo de compresión, NSR-10 C.9.5.2.5)
        p.Delta_LP = p.Delta_Inmediata * 2.0F   ' mm
        ' Límite según susceptibilidad del elemento (NSR-10 Tabla C.9.5(b))
        Dim limitLP As Single = If(p.ElementosSusceptibles, 480.0F, 240.0F)
        p.Delta_Adm_480 = (L / limitLP) * 1000.0F
        p.Verif_Deflexion_480 = (p.Delta_LP <= p.Delta_Adm_480)
    End Sub

    ''' <summary>
    ''' Doble refuerzo (h ≥ 0.20 m o ρ > 0.5·ρbal) y reparto del acero de
    ''' retracción. areaBarraTemp / areaBarraSup = área de la barra elegida en el
    ''' combo [mm²]; −1 si no hay selección (no se recalcula esa separación).
    ''' </summary>
    Public Shared Sub EvaluarDobleRefuerzo(p As Proyecto_Escaleras, areaBarraTemp As Single, areaBarraSup As Single)
        Dim h As Single = p.h, fy As Single = p.fy, b As Single = p.A_Estudio
        ' Criterio: h ≥ 0.20 m → doble capa recomendada (ACI 318 R.9.8.1)
        Dim por_espesor As Boolean = (h >= 0.20F)
        ' Criterio adicional: cuantía > 0.5·ρ_bal
        Dim rho_bal As Single = 0.85F * 0.85F * (p.fc / fy) * (600.0F / (600.0F + fy))
        Dim por_cuantia As Boolean = (p.Cuantia_Flexion > 0.5F * rho_bal)

        p.RequiereDobleRefuerzo = por_espesor OrElse por_cuantia

        ' ρ de retracción total (NSR-10 C.7.12.2.1b)
        Dim rho_ret As Single = If(fy >= 420, 0.0018F, 0.002F)

        If p.RequiereDobleRefuerzo Then
            ' Doble capa: el acero de retracción se reparte entre las dos (C.7.12.3)
            Dim rho_porCapa = rho_ret / 2.0F
            p.Acero_Temperatura = rho_porCapa * b * h * 1.0E6F          ' mm² — capa inferior
            p.Cuantia_Superior = rho_porCapa
            p.Acero_Superior_Requerido = rho_porCapa * b * h * 1.0E6F   ' mm² — capa superior
        Else
            ' Capa única: todo el acero de retracción va en la capa inferior
            p.Acero_Temperatura = rho_ret * b * h * 1.0E6F
            p.Cuantia_Superior = rho_ret
            p.Acero_Superior_Requerido = rho_ret * b * h * 1.0E6F
        End If

        ' Separación de temperatura con el As_req actualizado
        If areaBarraTemp >= 0 Then
            p.S_Temperatura = Math.Round(Math.Min(0.45F, areaBarraTemp / p.Acero_Temperatura), 2)
        End If

        ' Separación tentativa capa superior
        If p.RequiereDobleRefuerzo AndAlso areaBarraSup >= 0 Then
            p.S_Superior = Math.Round(Math.Min(0.45F, areaBarraSup / p.Acero_Superior_Requerido), 3)
        End If
    End Sub

End Class
