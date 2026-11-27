Imports System.Text.RegularExpressions
Imports ARCO.eNumeradores

' ════════════════════════════════════════════════════════════════════════════
'  MuroCombinacionesCService — qué combinaciones entran al cálculo de c
'
'  NSR-10 C.21.9.6.2: c es "la mayor profundidad del eje neutro calculada para
'  la fuerza axial mayorada y la resistencia nominal a momento CONSISTENTES CON
'  EL DESPLAZAMIENTO DE DISEÑO δu". El límite c_lim sale del δu del sismo en el
'  plano del muro, así que c tiene que salir del mismo sismo:
'
'     muro en X  →  combinaciones con sismo X principal  (1.0·Sx + 0.3·Sy)
'     muro en Y  →  combinaciones con sismo Y principal  (0.3·Sx + 1.0·Sy)
'
'  Gravedad sola, viento y envolventes no son consistentes con δu: no entran.
'  El criterio por ESFUERZOS (C.21.9.6.3) no usa esto; va con todas las
'  combinaciones de diseño.
'
'  Hasta 2026-11-27 c se tomaba sobre TODAS las combinaciones de diseño. Como
'  c depende solo de Pu (CalcularEjeNeutroDadoP), gobernaba la de mayor
'  compresión — típicamente 1.4CM o el sismo ortogonal — y no la del sismo en
'  el plano del muro.
'
'  Convención de nombres que reconoce (sin distinguir mayúsculas):
'     OrtX / OrtY            combinación ortogonal ya armada (1.0 + 0.3): la
'                            letra ES la dirección principal
'     SismoX, Sx, Ex, EQx, FHEx, SPx, ...  con coeficiente opcional delante
'  Si hay dos términos sísmicos, manda el de mayor coeficiente
'  ("1.2CM+1.0SismoX+0.3SismoY" → X). Empate X/Y → Ambiguo (no se propone).
'  Viento (Wx/Wy) NO es sismo.
' ════════════════════════════════════════════════════════════════════════════
Public Module MuroCombinacionesCService

    Public Enum eSismoPrincipal
        Ninguno     ' gravedad, viento, envolventes
        X
        Y
        Ambiguo     ' sismo en las dos direcciones con el mismo peso
    End Enum

    ' Prefijos de nombre de caso sísmico + dirección. "ORT" es la combinación
    ' ortogonal ya armada; el resto son casos simples.
    Private ReadOnly RxEtiquetaSismo As New Regex(
        "^(?<pre>ORT|SISMO|SIS|SPEC|SP|EQ|FHE|FH|S|E)[ _]?(?<dir>[XY])\d*$",
        RegexOptions.IgnoreCase Or RegexOptions.Compiled)

    ' Término de la suma: coeficiente opcional + etiqueta. "1.0OrtX", "0.3Sy", "SismoX".
    Private ReadOnly RxTermino As New Regex(
        "^(?<k>\d+(?:[.,]\d+)?)?\s*\*?\s*(?<lbl>[A-Za-z_][A-Za-z0-9_ ]*)$",
        RegexOptions.Compiled)

    ' Prefijo de numeración de la empresa: "(27_d) ", "(0) ".
    Private ReadOnly RxPrefijo As New Regex("^\s*\([^)]*\)\s*", RegexOptions.Compiled)

    ''' <summary>Dirección del sismo principal de una combinación, leída del nombre.</summary>
    Public Function ClasificarCombinacion(nombre As String) As eSismoPrincipal
        If String.IsNullOrWhiteSpace(nombre) Then Return eSismoPrincipal.Ninguno

        Dim s = MuroCService.NombreBase(nombre)      ' quita " (Max)" / " Min"
        s = RxPrefijo.Replace(s, "")
        ' Paréntesis internos ("(e=0.00)", "(R=4.50)") no son términos.
        s = Regex.Replace(s, "\([^)]*\)", " ")

        If s.IndexOf("envolvente", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
           s.IndexOf("envelope", StringComparison.OrdinalIgnoreCase) >= 0 Then
            Return eSismoPrincipal.Ninguno
        End If

        Dim kX As Double = 0, kY As Double = 0
        Dim ortX As Boolean = False, ortY As Boolean = False

        For Each crudo In s.Split({"+"c, "-"c}, StringSplitOptions.RemoveEmptyEntries)
            Dim m = RxTermino.Match(crudo.Trim())
            If Not m.Success Then Continue For

            Dim lbl = m.Groups("lbl").Value.Trim()
            Dim mS = RxEtiquetaSismo.Match(lbl)
            If Not mS.Success Then Continue For

            Dim k As Double = 1.0
            If m.Groups("k").Success Then
                Double.TryParse(m.Groups("k").Value.Replace(","c, "."c),
                                Globalization.NumberStyles.Float,
                                Globalization.CultureInfo.InvariantCulture, k)
            End If

            Dim esX = mS.Groups("dir").Value.ToUpperInvariant() = "X"
            Dim esOrt = mS.Groups("pre").Value.ToUpperInvariant() = "ORT"
            If esX Then
                kX = Math.Max(kX, k) : ortX = ortX OrElse esOrt
            Else
                kY = Math.Max(kY, k) : ortY = ortY OrElse esOrt
            End If
        Next

        ' Una ortogonal ya armada manda sobre cualquier coeficiente.
        If ortX AndAlso Not ortY Then Return eSismoPrincipal.X
        If ortY AndAlso Not ortX Then Return eSismoPrincipal.Y

        If kX = 0 AndAlso kY = 0 Then Return eSismoPrincipal.Ninguno
        If kX > kY Then Return eSismoPrincipal.X
        If kY > kX Then Return eSismoPrincipal.Y
        Return eSismoPrincipal.Ambiguo
    End Function

    ''' <summary>Combinaciones propuestas para c de los muros en la dirección dada.</summary>
    Public Function ProponerCombinacionesC(combos As IEnumerable(Of String),
                                           direccion As eDireccion) As List(Of String)
        Dim objetivo = If(direccion = eDireccion.Y, eSismoPrincipal.Y, eSismoPrincipal.X)
        If combos Is Nothing Then Return New List(Of String)()
        Return combos.Where(Function(c) ClasificarCombinacion(c) = objetivo).ToList()
    End Function

    ''' <summary>
    ''' Dirección de un muro a partir del AxisAngle de ETABS (eje local 1, a lo
    ''' largo del muro, medido desde X global). Hasta 2026-11-27 la regla era
    ''' "ángulo &gt; 10 → Y", que marcaba como Y un muro a 180°.
    ''' </summary>
    Public Function DireccionPorAngulo(anguloGrados As Double) As eDireccion
        Dim r = anguloGrados * Math.PI / 180.0
        Return If(Math.Abs(Math.Sin(r)) > Math.Abs(Math.Cos(r)), eDireccion.Y, eDireccion.X)
    End Function

End Module
