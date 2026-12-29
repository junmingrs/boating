#ifndef GERSTNER_WAVES_INCLUDED
#define GERSTNER_WAVES_INCLUDED
// The same waves as WaterPhysics.cs, which also sets every value here. Change both together.
#define GERSTNER_COUNT 8
float4 _GerstnerShape[GERSTNER_COUNT];  // xy: direction, z: sideways reach (Q * amplitude), w: amplitude
float4 _GerstnerMotion[GERSTNER_COUNT]; // x: wavenumber, y: radians per second, z: phase
float4 _GerstnerArea; // xy: centre, zw: half size. All zero means flat water.
float4 _GerstnerTime; // x: seconds, y: metres over which waves calm down at the area's edge, z: 1 / total amplitude

struct GerstnerPoint { float3 offset, tangent, binormal, normal; float crest; };

// Smooth step and its slope, along one axis of the wave area.
float2 GerstnerEdge(float from, float size, float fade)
{
    float s = from < 0 ? -1 : 1, x = saturate((size - abs(from)) / fade);
    return float2(x * x * (3 - 2 * x), x > 0 && x < 1 ? -s * 6 * x * (1 - x) / fade : 0);
}

// Position and exact derivatives of eight summed Gerstner waves at a resting point.
GerstnerPoint GerstnerAt(float2 p)
{
    float3 o = 0, dx = 0, dz = 0;
    [unroll] for (int i = 0; i < GERSTNER_COUNT; i++)
    {
        float2 d = _GerstnerShape[i].xy; float q = _GerstnerShape[i].z, a = _GerstnerShape[i].w, k = _GerstnerMotion[i].x, s, c;
        sincos(k * dot(d, p) - _GerstnerMotion[i].y * _GerstnerTime.x + _GerstnerMotion[i].z, s, c);
        o += float3(q * d.x * c, a * s, q * d.y * c);
        dx += float3(-q * d.x * d.x * s, a * d.x * c, -q * d.x * d.y * s) * k;
        dz += float3(-q * d.x * d.y * s, a * d.y * c, -q * d.y * d.y * s) * k;
    }
    float2 ex = GerstnerEdge(p.x - _GerstnerArea.x, _GerstnerArea.z, max(_GerstnerTime.y, 1e-3)), ez = GerstnerEdge(p.y - _GerstnerArea.y, _GerstnerArea.w, max(_GerstnerTime.y, 1e-3));
    float edge = ex.x * ez.x;
    GerstnerPoint g; g.offset = o * edge;
    g.tangent = float3(1, 0, 0) + dx * edge + o * ex.y * ez.x;
    g.binormal = float3(0, 0, 1) + dz * edge + o * ex.x * ez.y;
    g.normal = normalize(cross(g.binormal, g.tangent));
    g.crest = saturate(g.offset.y * _GerstnerTime.z * 0.5 + 0.5);
    return g;
}
#endif
