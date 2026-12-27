// Linear fog of a stage. The alpha of the colour switches it on, the range is in PC units.
float4 _Haze,_HazeRange;
float3 Haze(float3 color,float depth)
{
    return lerp(color,_Haze.rgb,_Haze.a*saturate((depth-_HazeRange.x)/max(.01,_HazeRange.y-_HazeRange.x)));
}
