// Mirrors StreetDispatch.Placement. All fields are multiples of 16 bytes.
struct StreetInstance {
    float4x4 world;
    float4x4 inverseWorld;
    float4 center;
    float4 extent;
};
StructuredBuffer<StreetInstance> _StreetInputs;
