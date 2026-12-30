#include <vulkan/vulkan.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
// stat vert.spv frag.spv nInputs "binding:type:stage ..."  type 0 sampler 2 sampled image 6 ubo
#define CK(x) do{VkResult r_=(x); if(r_){printf("fail %d line %d\n",r_,__LINE__);exit(1);} }while(0)
static VkShaderModule mod(VkDevice d,const char*p){FILE*f=fopen(p,"rb");fseek(f,0,2);long n=ftell(f);rewind(f);uint32_t*b=malloc(n);fread(b,1,n,f);fclose(f);VkShaderModuleCreateInfo c={VK_STRUCTURE_TYPE_SHADER_MODULE_CREATE_INFO,0,0,n,b};VkShaderModule m;CK(vkCreateShaderModule(d,&c,0,&m));return m;}
int main(int ac,char**av){
 VkApplicationInfo ai={VK_STRUCTURE_TYPE_APPLICATION_INFO};ai.apiVersion=VK_API_VERSION_1_1;
 VkInstanceCreateInfo ic={VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO};ic.pApplicationInfo=&ai;VkInstance I;CK(vkCreateInstance(&ic,0,&I));
 uint32_t n=1;VkPhysicalDevice P;vkEnumeratePhysicalDevices(I,&n,&P);if(!n){printf("no device\n");return 1;}
 VkPhysicalDeviceProperties pp;vkGetPhysicalDeviceProperties(P,&pp);if(getenv("NAME"))printf("%s\n",pp.deviceName);
 float q=1;VkDeviceQueueCreateInfo qc={VK_STRUCTURE_TYPE_DEVICE_QUEUE_CREATE_INFO,0,0,0,1,&q};
 VkPhysicalDevicePipelineExecutablePropertiesFeaturesKHR pe={VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_PIPELINE_EXECUTABLE_PROPERTIES_FEATURES_KHR,0,1};
 const char*ex[]={"VK_KHR_pipeline_executable_properties"};
 VkDeviceCreateInfo dc={VK_STRUCTURE_TYPE_DEVICE_CREATE_INFO,&pe,0,1,&qc,0,0,1,ex};VkDevice D;CK(vkCreateDevice(P,&dc,0,&D));
 VkDescriptorSetLayoutBinding b[64];int nb=0;char*t=strtok(av[4]," ");while(t){int bi,ty;sscanf(t,"%d:%d",&bi,&ty);b[nb++]=(VkDescriptorSetLayoutBinding){bi,ty,1,VK_SHADER_STAGE_VERTEX_BIT|VK_SHADER_STAGE_FRAGMENT_BIT,0};t=strtok(0," ");}
 VkDescriptorSetLayoutCreateInfo lc={VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO,0,0,nb,b};VkDescriptorSetLayout L;CK(vkCreateDescriptorSetLayout(D,&lc,0,&L));
 VkPushConstantRange pcr={VK_SHADER_STAGE_VERTEX_BIT|VK_SHADER_STAGE_FRAGMENT_BIT,0,256};VkPipelineLayoutCreateInfo pl={VK_STRUCTURE_TYPE_PIPELINE_LAYOUT_CREATE_INFO,0,0,1,&L,1,&pcr};VkPipelineLayout PL;CK(vkCreatePipelineLayout(D,&pl,0,&PL));
 VkAttachmentDescription at[2]={{0,VK_FORMAT_R8G8B8A8_SRGB,4,VK_ATTACHMENT_LOAD_OP_CLEAR,VK_ATTACHMENT_STORE_OP_STORE,2,1,0,VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL},{0,VK_FORMAT_D24_UNORM_S8_UINT,4,VK_ATTACHMENT_LOAD_OP_CLEAR,VK_ATTACHMENT_STORE_OP_DONT_CARE,2,1,0,VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL}};
 VkAttachmentReference cr={0,VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL},dr={1,VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL};
 VkSubpassDescription sp={0};sp.colorAttachmentCount=1;sp.pColorAttachments=&cr;sp.pDepthStencilAttachment=&dr;
 VkRenderPassCreateInfo rc={VK_STRUCTURE_TYPE_RENDER_PASS_CREATE_INFO,0,0,2,at,1,&sp};VkRenderPass R;CK(vkCreateRenderPass(D,&rc,0,&R));
 VkPipelineShaderStageCreateInfo st[2]={{VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,0,0,VK_SHADER_STAGE_VERTEX_BIT,mod(D,av[1]),"main"},{VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,0,0,VK_SHADER_STAGE_FRAGMENT_BIT,mod(D,av[2]),"main"}};
 int na=atoi(av[3]);VkVertexInputAttributeDescription va[16];for(int i=0;i<na;i++)va[i]=(VkVertexInputAttributeDescription){i,0,VK_FORMAT_R32G32B32A32_SFLOAT,i*16};
 VkVertexInputBindingDescription vb={0,na*16,0};
 VkPipelineVertexInputStateCreateInfo vi={VK_STRUCTURE_TYPE_PIPELINE_VERTEX_INPUT_STATE_CREATE_INFO,0,0,1,&vb,na,va};
 VkPipelineInputAssemblyStateCreateInfo ia={VK_STRUCTURE_TYPE_PIPELINE_INPUT_ASSEMBLY_STATE_CREATE_INFO,0,0,VK_PRIMITIVE_TOPOLOGY_TRIANGLE_LIST};
 VkViewport vp={0,0,1600,720,0,1};VkRect2D sc={{0,0},{1600,720}};VkPipelineViewportStateCreateInfo vs={VK_STRUCTURE_TYPE_PIPELINE_VIEWPORT_STATE_CREATE_INFO,0,0,1,&vp,1,&sc};
 VkPipelineRasterizationStateCreateInfo rs={VK_STRUCTURE_TYPE_PIPELINE_RASTERIZATION_STATE_CREATE_INFO};rs.lineWidth=1;
 VkPipelineMultisampleStateCreateInfo ms={VK_STRUCTURE_TYPE_PIPELINE_MULTISAMPLE_STATE_CREATE_INFO,0,0,4};
 VkPipelineDepthStencilStateCreateInfo ds={VK_STRUCTURE_TYPE_PIPELINE_DEPTH_STENCIL_STATE_CREATE_INFO};ds.depthTestEnable=1;ds.depthWriteEnable=1;ds.depthCompareOp=VK_COMPARE_OP_GREATER_OR_EQUAL;
 VkPipelineColorBlendAttachmentState ca={0};ca.colorWriteMask=15;VkPipelineColorBlendStateCreateInfo cb={VK_STRUCTURE_TYPE_PIPELINE_COLOR_BLEND_STATE_CREATE_INFO};cb.attachmentCount=1;cb.pAttachments=&ca;
 VkGraphicsPipelineCreateInfo g={VK_STRUCTURE_TYPE_GRAPHICS_PIPELINE_CREATE_INFO};g.flags=VK_PIPELINE_CREATE_CAPTURE_STATISTICS_BIT_KHR;g.stageCount=2;g.pStages=st;g.pVertexInputState=&vi;g.pInputAssemblyState=&ia;g.pViewportState=&vs;g.pRasterizationState=&rs;g.pMultisampleState=&ms;g.pDepthStencilState=&ds;g.pColorBlendState=&cb;g.layout=PL;g.renderPass=R;
 VkPipeline p;CK(vkCreateGraphicsPipelines(D,0,1,&g,0,&p));
 PFN_vkGetPipelineExecutablePropertiesKHR gp=(void*)vkGetDeviceProcAddr(D,"vkGetPipelineExecutablePropertiesKHR");PFN_vkGetPipelineExecutableStatisticsKHR gs=(void*)vkGetDeviceProcAddr(D,"vkGetPipelineExecutableStatisticsKHR");
 VkPipelineInfoKHR pi={VK_STRUCTURE_TYPE_PIPELINE_INFO_KHR,0,p};uint32_t ne=8;VkPipelineExecutablePropertiesKHR ep[8];for(int i=0;i<8;i++)ep[i]=(VkPipelineExecutablePropertiesKHR){VK_STRUCTURE_TYPE_PIPELINE_EXECUTABLE_PROPERTIES_KHR};gp(D,&pi,&ne,ep);
 for(uint32_t e=0;e<ne;e++){VkPipelineExecutableInfoKHR ei={VK_STRUCTURE_TYPE_PIPELINE_EXECUTABLE_INFO_KHR,0,p,e};uint32_t ns=40;VkPipelineExecutableStatisticKHR s[40];for(int i=0;i<40;i++)s[i]=(VkPipelineExecutableStatisticKHR){VK_STRUCTURE_TYPE_PIPELINE_EXECUTABLE_STATISTIC_KHR};gs(D,&ei,&ns,s);
  printf("%s",ep[e].name);for(uint32_t i=0;i<ns;i++){if(s[i].format==VK_PIPELINE_EXECUTABLE_STATISTIC_FORMAT_FLOAT64_KHR)printf("|%s=%.2f",s[i].name,s[i].value.f64);else printf("|%s=%llu",s[i].name,(unsigned long long)s[i].value.u64);}printf("\n");}
 fflush(stdout);_exit(0);
}
